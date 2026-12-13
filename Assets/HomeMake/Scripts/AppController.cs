using System;
using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    public enum Tool
    {
        View,        // 見る・選ぶ
        Background,  // 下絵 (図面画像)
        Wall,        // 壁を描く
        Room,        // 部屋 (床) を描く
        Opening,     // ドア・窓
        Furniture,   // 家具
        File,        // 保存・読み込み
    }

    /// <summary>アプリ全体の操作と画面。</summary>
    public class AppController : MonoBehaviour
    {
        HomeProject project = new HomeProject();
        HomeBuilder builder;
        CameraRig rig;
        LineDrawer lines;
        FileBridge files;

        Tool tool = Tool.View;

        // ---- 階 ----
        int curFloor;           // 今見ている・編集している階 (0 = 1F)
        float E(int floor) => project.Elevation(floor);
        float PlanY => E(curFloor) + 3.2f; // 平面図で線やラベルを描く高さ (壁の上)

        // ---- 選択 ----
        enum Sel { None, Wall, Opening, Room, Furniture, Roof, Ground, Fence, Carport }
        Sel selKind = Sel.None;
        int selId;
        int selIndex;

        // ---- 元に戻す / やり直す ----
        readonly List<string> undoStack = new List<string>();
        readonly List<string> redoStack = new List<string>();
        const int MaxUndo = 60;

        // ---- 保存 ----
        bool dirty;
        float dirtyTime;
        bool bgImageChanged;
        byte[] bgBytes;

        // ---- 壁ツール ----
        float newWallThickness = 0.12f;
        float newWallHeight = 2.4f;
        float grid = 0.05f;
        bool orthoAssist = true;
        bool chainActive;
        Vector2 chainStart, chainLast;
        Vector2 hoverPoint;
        bool hasHover;

        // ---- 部屋ツール ----
        readonly List<Vector2> roomPts = new List<Vector2>();
        string newRoomName = "洋室";
        SurfacePattern newRoomPattern = SurfacePattern.Wood;
        static readonly string[] RoomNames =
            { "LDK", "リビング", "ダイニング", "キッチン", "洋室", "和室", "寝室", "子供部屋", "書斎", "浴室", "洗面所", "トイレ", "玄関", "廊下", "収納", "バルコニー" };

        // ---- 建具ツール ----
        OpeningType newOpType = OpeningType.Door;
        float newOpWidth = 0.8f;

        // ---- 下絵ツール ----
        int calibStep;          // 0: なし 1: 1点目待ち 2: 2点目待ち 3: 長さ入力
        Vector2 calibA, calibB;
        float calibLength = 1f;
        bool bgMoveMode;

        // ---- 家具ツール ----
        int furnCategory;

        // ---- 表示 ----
        bool wallCut;
        bool roofView;          // 「屋根」を選んでいる (家全体に屋根を載せて表示)
        bool showRoomLabels = true;   // 部屋の名前と広さを表示する
        bool HasRoofs => project.roofs != null && project.roofs.Count > 0;
        bool panelCollapsed;
        Vector2 panelScroll;
        string toastText;
        float toastUntil;
        bool confirmNew;
        Vector2 walkHold;

        // ---- ポインタ ----
        enum Drag { None, Camera, Furniture, Endpoint, Background }
        Drag drag = Drag.None;
        bool pointerDown, pointerDragging, pointerOverUi;
        Vector2 pointerStart, pointerLast;
        int pointerButton;
        bool multiTouch;
        float pinchDist;
        Vector2 pinchMid;
        string dragUndo;
        Vector2 dragOffset;
        Vector2 dragEndpointFrom;
        Vector3 dragGroundLast;

        // ---- レイアウト (論理ピクセル) ----
        Rect topRect, panelRect, viewRect, floorRect, padRect, toastRect;

        // =====================================================================
        // 起動
        // =====================================================================

        public void Init(CameraRig rigIn)
        {
            rig = rigIn;
            builder = new GameObject("House").AddComponent<HomeBuilder>();
            lines = new GameObject("Overlay").AddComponent<LineDrawer>();
            files = new GameObject(FileBridge.ObjectName).AddComponent<FileBridge>();

            if (FileBridge.LoadLocal(out var json, out var img) && TryLoadJson(json, out var p))
            {
                project = p;
                bgBytes = img;
                LoadBackgroundTexture(img);
                Toast("前回の続きから開きました");
            }
            else if (TryLoadBundledHouse(out var house))
            {
                project = house;
                Toast("家のデータを表示しています");
            }
            else
            {
                project = SampleHouse.Create();
                Toast("サンプルの家を表示しています");
            }
            Rebuild();
            FrameAll();
        }

        /// <summary>
        /// アプリに同梱した家のデータ (Resources/HomeMake/DefaultHouse.json、書き出した JSON と同じ形) を読む。
        /// 個人の家のデータなので、ファイルはリポジトリには入れない (.gitignore)。無ければサンプルの家を使う。
        /// </summary>
        static bool? hasBundledHouse;
        static bool HasBundledHouse => hasBundledHouse ??= Resources.Load<TextAsset>("HomeMake/DefaultHouse") != null;

        static bool TryLoadBundledHouse(out HomeProject p)
        {
            p = null;
            var ta = Resources.Load<TextAsset>("HomeMake/DefaultHouse");
            if (ta == null) return false;
            try
            {
                var pf = JsonUtility.FromJson<ProjectFile>(ta.text);
                p = pf?.project;
                return p != null && p.walls != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HomeMake] 同梱の家のデータを読めません: " + e.Message);
                return false;
            }
        }

        static bool TryLoadJson(string json, out HomeProject p)
        {
            p = null;
            try
            {
                p = JsonUtility.FromJson<HomeProject>(json);
                return p != null && p.walls != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HomeMake] JSON の読み込みに失敗: " + e.Message);
                return false;
            }
        }

        // =====================================================================
        // データ変更
        // =====================================================================

        void RecordUndo()
        {
            undoStack.Add(JsonUtility.ToJson(project));
            if (undoStack.Count > MaxUndo) undoStack.RemoveAt(0);
            redoStack.Clear();
        }

        void PushUndoSnapshot(string json)
        {
            undoStack.Add(json);
            if (undoStack.Count > MaxUndo) undoStack.RemoveAt(0);
            redoStack.Clear();
        }

        void Undo()
        {
            if (undoStack.Count == 0) { Toast("これ以上戻せません"); return; }
            redoStack.Add(JsonUtility.ToJson(project));
            project = JsonUtility.FromJson<HomeProject>(undoStack[undoStack.Count - 1]);
            undoStack.RemoveAt(undoStack.Count - 1);
            EndChain();
            Changed();
        }

        void Redo()
        {
            if (redoStack.Count == 0) { Toast("やり直す操作がありません"); return; }
            undoStack.Add(JsonUtility.ToJson(project));
            project = JsonUtility.FromJson<HomeProject>(redoStack[redoStack.Count - 1]);
            redoStack.RemoveAt(redoStack.Count - 1);
            Changed();
        }

        void Changed(bool rebuild = true)
        {
            dirty = true;
            dirtyTime = Time.unscaledTime;
            if (rebuild) Rebuild();
            ValidateSelection();
        }

        void Rebuild()
        {
            project.EnsureLevels();
            curFloor = Mathf.Clamp(curFloor, 0, project.levels.Count - 1);
            float gy = E(curFloor);
            if (!Mathf.Approximately(rig.groundY, gy)) rig.SetGround(gy);
            builder.activeFloor = curFloor;
            builder.wallCutHeight = wallCut && rig.mode != ViewMode.Plan ? 1.0f : 0f;
            builder.isPlanView = rig.mode == ViewMode.Plan;
            if (roofView && !HasRoofs) roofView = false;
            builder.showRoofs = roofView;
            builder.Rebuild(project);
        }

        void SetFloor(int f)
        {
            f = Mathf.Clamp(f, 0, project.levels.Count - 1);
            if (f == curFloor && !roofView) return;
            curFloor = f;
            roofView = false;
            EndChain();
            roomPts.Clear();
            selKind = Sel.None;
            Rebuild();
            Toast(project.levels[f].name + " を表示しています");
        }

        /// <summary>「屋根」: いちばん上の階まで表示して屋根を載せる。</summary>
        void SetRoofView()
        {
            if (roofView || !HasRoofs) return;
            roofView = true;
            curFloor = project.levels.Count - 1;
            EndChain();
            roomPts.Clear();
            selKind = Sel.None;
            // 屋根の下では描けないので、描くツールは「見る」に戻す
            if (tool == Tool.Wall || tool == Tool.Room || tool == Tool.Opening || tool == Tool.Background) tool = Tool.View;
            Rebuild();
            Toast("屋根を表示しています");
        }

        void SaveNow()
        {
            FileBridge.SaveLocal(JsonUtility.ToJson(project), bgBytes, bgImageChanged);
            bgImageChanged = false;
            dirty = false;
        }

        void Toast(string text, float seconds = 2.8f)
        {
            toastText = text;
            toastUntil = Time.unscaledTime + seconds;
        }

        void FrameAll()
        {
            if (project.TryGetBounds(out var b)) rig.Frame(b);
            else rig.Frame(new Bounds(new Vector3(5, 0, 4), new Vector3(10, 2, 8)));
        }

        // =====================================================================
        // 選択
        // =====================================================================

        Wall SelWall => (selKind == Sel.Wall || selKind == Sel.Opening) ? project.FindWall(selId) : null;
        Room SelRoom => selKind == Sel.Room ? project.FindRoom(selId) : null;
        FurnitureItem SelFurniture => selKind == Sel.Furniture ? project.FindFurniture(selId) : null;
        Roof SelectedRoof => selKind == Sel.Roof ? project.FindRoof(selId) : null;
        GroundArea SelectedGround => selKind == Sel.Ground ? project.FindGround(selId) : null;
        Fence SelectedFence => selKind == Sel.Fence ? project.FindFence(selId) : null;
        Carport SelectedCarport => selKind == Sel.Carport ? project.FindCarport(selId) : null;

        Opening SelOpening
        {
            get
            {
                if (selKind != Sel.Opening) return null;
                var w = project.FindWall(selId);
                return w != null && selIndex >= 0 && selIndex < w.openings.Count ? w.openings[selIndex] : null;
            }
        }

        void Select(Sel kind, int id, int index = 0)
        {
            selKind = kind;
            selId = id;
            selIndex = index;
            panelScroll = Vector2.zero;
            if (kind != Sel.None && panelCollapsed) panelCollapsed = false;
        }

        void ValidateSelection()
        {
            bool ok;
            switch (selKind)
            {
                case Sel.Wall: ok = SelWall != null; break;
                case Sel.Opening: ok = SelOpening != null; break;
                case Sel.Room: ok = SelRoom != null; break;
                case Sel.Furniture: ok = SelFurniture != null; break;
                case Sel.Roof: ok = SelectedRoof != null; break;
                case Sel.Ground: ok = SelectedGround != null; break;
                case Sel.Fence: ok = SelectedFence != null; break;
                case Sel.Carport: ok = SelectedCarport != null; break;
                default: ok = true; break;
            }
            if (!ok) selKind = Sel.None;
        }

        bool RaycastScene(Vector2 screen, out RaycastHit hit)
        {
            return Physics.Raycast(rig.ScreenRay(screen), out hit, 1000f);
        }

        // =====================================================================
        // 毎フレーム
        // =====================================================================

        void Update()
        {
            EnsureFloorState();
            Ui.UpdateScale();
            ComputeLayout();
            HandleKeyboard();
            HandleWalkMovement();
            HandlePointer();
            DrawOverlay();

            if (dirty && Time.unscaledTime - dirtyTime > 1.5f) SaveNow();
        }

        void ComputeLayout()
        {
            float W = Ui.W, H = Ui.H;
            bool narrow = Ui.Narrow;
            float topH = narrow ? 96f : 52f;
            topRect = new Rect(0, 0, W, topH);

            float viewW = narrow ? Mathf.Min(W - 12f, 430f) : 456f;
            if (narrow)
            {
                float ph = panelCollapsed ? 44f : Mathf.Clamp(H * 0.4f, 160f, 380f);
                panelRect = new Rect(6, H - ph - 6, W - 12, ph);
                viewRect = new Rect(W - viewW - 6, panelRect.y - 50, viewW, 46);
            }
            else
            {
                float ph = panelCollapsed ? 44f : Mathf.Min(H - topH - 20f, 620f);
                panelRect = new Rect(10, topH + 10, 340, ph);
                viewRect = new Rect(W - viewW - 10, H - 56, viewW, 46);
            }
            // 階の切り替え (1F / 2F …)。PC では表示切り替えの左、スマホではその上の右端
            int nLevels = project.levels != null ? Mathf.Max(1, project.levels.Count) : 1;
            float floorW = (nLevels + (HasRoofs ? 1 : 0)) * 54f + 8f;
            floorRect = narrow
                ? new Rect(W - floorW - 6, viewRect.y - 50, floorW, 46)
                : new Rect(viewRect.x - floorW - 8, viewRect.y, floorW, 46);
            // 十字ボタン (移動)。どの表示でも画面の右側に出す
            padRect = narrow
                ? new Rect(W - 162, floorRect.y - 156, 156, 150)
                : new Rect(W - 166, Mathf.Max(topH + 10f, H * 0.5f - 75f), 156, 150);
            toastRect = new Rect(W * 0.5f - 180, viewRect.y - (narrow ? 110 : 60), 360, 44);
        }

        bool IsOverUi(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x / Ui.Scale, (Screen.height - screenPos.y) / Ui.Scale);
            return topRect.Contains(p) || panelRect.Contains(p) || viewRect.Contains(p) || floorRect.Contains(p) || padRect.Contains(p);
        }

        void HandleKeyboard()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) { if (Input.GetKey(KeyCode.LeftShift)) Redo(); else Undo(); }
            if (ctrl && Input.GetKeyDown(KeyCode.Y)) Redo();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (chainActive) EndChain();
                else if (roomPts.Count > 0) roomPts.Clear();
                else if (calibStep > 0) calibStep = 0;
                else Select(Sel.None, 0);
            }
            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))
            {
                if (GUIUtility.keyboardControl == 0) DeleteSelection();
            }
            if (Input.GetKeyDown(KeyCode.R) && SelFurniture != null) RotateFurniture(Input.GetKey(KeyCode.LeftShift) ? -90f : 90f);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (tool == Tool.Wall) EndChain();
                if (tool == Tool.Room) FinishRoom();
            }
        }

        void HandleWalkMovement()
        {
            Vector2 mv = walkHold;
            walkHold = Vector2.zero;
            if (rig.mode != ViewMode.Walk)
            {
                // 平面図・3D: 十字ボタンで高さと向きを変えずに水平移動
                if (mv.sqrMagnitude > 0f) rig.Slide(Vector2.ClampMagnitude(mv, 1f), Time.deltaTime);
                return;
            }
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) mv.y += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) mv.y -= 1;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) mv.x -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) mv.x += 1;
            if (mv.sqrMagnitude > 0f) rig.Move(Vector2.ClampMagnitude(mv, 1f) * 1.4f * Time.deltaTime);
            walkHold = Vector2.zero;
        }

        // =====================================================================
        // タップ・ドラッグ
        // =====================================================================

        void HandlePointer()
        {
            // ---- 2 本指: ピンチで拡大縮小、移動でパン ----
            if (Input.touchCount >= 2)
            {
                var t0 = Input.GetTouch(0);
                var t1 = Input.GetTouch(1);
                Vector2 mid = (t0.position + t1.position) * 0.5f;
                float dist = Vector2.Distance(t0.position, t1.position);
                if (!multiTouch || t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
                {
                    if (pointerDown) CancelPointer();
                    multiTouch = true;
                    pinchDist = dist;
                    pinchMid = mid;
                    return;
                }
                if (pinchDist > 1f && dist > 1f)
                {
                    float factor = dist / pinchDist;
                    rig.ZoomAt(mid, factor); // 2 本指の中点に向かって拡大・縮小
                }
                if (rig.mode != ViewMode.Walk) rig.Pan(mid - pinchMid);
                pinchDist = dist;
                pinchMid = mid;
                return;
            }
            if (multiTouch)
            {
                if (Input.touchCount == 0) multiTouch = false;
                return;
            }

            // ---- 1 本指 / マウス ----
            Vector2 pos;
            bool down, held, up;
            int button = 0;
            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                pos = t.position;
                down = t.phase == TouchPhase.Began;
                up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                held = !up;
                hasHover = false;
            }
            else
            {
                pos = Input.mousePosition;
                down = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
                held = Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);
                up = !held && pointerDown;
                if (Input.GetMouseButtonDown(1)) button = 1;
                else if (Input.GetMouseButtonDown(2)) button = 2;

                // ホイールで拡大縮小
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0.01f && !IsOverUi(pos))
                {
                    float factor = Mathf.Pow(1.12f, Mathf.Clamp(wheel, -3f, 3f));
                    rig.ZoomAt(pos, factor); // マウスの位置に向かって拡大・縮小
                }
                UpdateHover(pos);
            }

            if (down && !pointerDown)
            {
                pointerDown = true;
                pointerDragging = false;
                pointerStart = pointerLast = pos;
                pointerButton = button;
                pointerOverUi = IsOverUi(pos);
                if (!pointerOverUi) OnPointerDown(pos);
                return;
            }

            if (pointerDown && held)
            {
                Vector2 delta = pos - pointerLast;
                if (!pointerDragging && (pos - pointerStart).magnitude > 8f * Ui.Scale) pointerDragging = true;
                if (pointerDragging && !pointerOverUi && delta.sqrMagnitude > 0f) OnPointerDrag(pos, delta);
                pointerLast = pos;
            }

            if (pointerDown && up)
            {
                pointerDown = false;
                if (!pointerOverUi)
                {
                    if (!pointerDragging && pointerButton == 0) OnTap(pos);
                    OnPointerUp();
                }
                drag = Drag.None;
            }
        }

        void CancelPointer()
        {
            if (drag == Drag.Furniture || drag == Drag.Endpoint || drag == Drag.Background) OnPointerUp();
            pointerDown = false;
            drag = Drag.None;
        }

        void UpdateHover(Vector2 pos)
        {
            hasHover = false;
            if (tool != Tool.Wall && tool != Tool.Room) return;
            if (IsOverUi(pos)) return;
            if (!rig.ScreenToGround(pos, out var g)) return;
            Vector2? from = tool == Tool.Wall && chainActive ? chainLast : (tool == Tool.Room && roomPts.Count > 0 ? roomPts[roomPts.Count - 1] : (Vector2?)null);
            hoverPoint = Snap(new Vector2(g.x, g.z), from);
            hasHover = true;
        }

        void OnPointerDown(Vector2 pos)
        {
            drag = Drag.Camera;
            if (pointerButton != 0) return;

            if ((tool == Tool.View || tool == Tool.Furniture) && rig.mode != ViewMode.Walk && RaycastScene(pos, out var hit))
            {
                var fr = hit.collider.GetComponentInParent<FurnitureRef>();
                if (fr != null && rig.ScreenToGround(pos, out var g))
                {
                    var item = project.FindFurniture(fr.furnitureId);
                    // 選択済みの家具だけをドラッグで動かす (うっかり動かさないように。未選択ならタップで選択)
                    if (item != null && selKind == Sel.Furniture && selId == item.id)
                    {
                        drag = Drag.Furniture;
                        dragUndo = JsonUtility.ToJson(project);
                        dragOffset = new Vector2(g.x, g.z) - item.pos;
                        return;
                    }
                }
            }
            if (tool == Tool.Wall && !chainActive && rig.ScreenToGround(pos, out var gw))
            {
                if (FindNearPoint(new Vector2(gw.x, gw.z), 18f, out var ep))
                {
                    drag = Drag.Endpoint;
                    dragEndpointFrom = ep;
                    dragUndo = JsonUtility.ToJson(project);
                    return;
                }
            }
            if (tool == Tool.Background && bgMoveMode && project.background.hasImage && rig.ScreenToGround(pos, out var gb))
            {
                drag = Drag.Background;
                dragGroundLast = gb;
                dragUndo = JsonUtility.ToJson(project);
            }
        }

        void OnPointerDrag(Vector2 pos, Vector2 delta)
        {
            switch (drag)
            {
                case Drag.Camera:
                    if (pointerButton == 1 || pointerButton == 2 || rig.mode == ViewMode.Plan) rig.Pan(delta);
                    else rig.Rotate(delta);
                    break;

                case Drag.Furniture:
                {
                    var item = SelFurniture;
                    if (item == null || !rig.ScreenToGround(pos, out var g)) break;
                    Vector2 p = new Vector2(g.x, g.z) - dragOffset;
                    p = new Vector2(Mathf.Round(p.x / 0.05f) * 0.05f, Mathf.Round(p.y / 0.05f) * 0.05f);
                    item.pos = p;
                    if (builder.furnitureObjects.TryGetValue(item.id, out var go) && go != null)
                        go.transform.localPosition = new Vector3(p.x, HomeBuilder.FurnitureBaseY(project, item), p.y);
                    break;
                }

                case Drag.Endpoint:
                {
                    if (!rig.ScreenToGround(pos, out var g)) break;
                    Vector2 p = Snap(new Vector2(g.x, g.z), null, dragEndpointFrom);
                    if ((p - dragEndpointFrom).sqrMagnitude < 1e-8f) break;
                    MovePoint(dragEndpointFrom, p);
                    dragEndpointFrom = p;
                    Rebuild();
                    break;
                }

                case Drag.Background:
                {
                    if (!rig.ScreenToGround(pos, out var g)) break;
                    Vector3 d = g - dragGroundLast;
                    project.background.origin += new Vector2(d.x, d.z);
                    dragGroundLast = g;
                    builder.UpdateBackground(project.background);
                    break;
                }
            }
        }

        void OnPointerUp()
        {
            if ((drag == Drag.Furniture || drag == Drag.Endpoint || drag == Drag.Background) && pointerDragging)
            {
                if (dragUndo != null) PushUndoSnapshot(dragUndo);
                Changed(drag != Drag.Furniture);
                if (drag == Drag.Furniture) dirty = true;
            }
            dragUndo = null;
        }

        void OnTap(Vector2 pos)
        {
            rig.ScreenToGround(pos, out var g3);
            Vector2 g = new Vector2(g3.x, g3.z);
            switch (tool)
            {
                case Tool.View:
                case Tool.Furniture:
                    TapSelect(pos);
                    break;
                case Tool.Wall:
                    TapWall(g);
                    break;
                case Tool.Room:
                    TapRoom(g);
                    break;
                case Tool.Opening:
                    TapOpening(pos);
                    break;
                case Tool.Background:
                    TapBackground(g);
                    break;
            }
        }

        void TapSelect(Vector2 pos)
        {
            if (rig.mode == ViewMode.Walk) return;
            if (!RaycastScene(pos, out var hit)) { Select(Sel.None, 0); return; }
            var c = hit.collider;
            var fr = c.GetComponentInParent<FurnitureRef>();
            if (fr != null) { Select(Sel.Furniture, fr.furnitureId); return; }
            if (tool == Tool.Furniture) { Select(Sel.None, 0); return; }
            var or = c.GetComponent<OpeningRef>();
            if (or != null) { Select(Sel.Opening, or.wallId, or.index); return; }
            var wr = c.GetComponentInParent<WallRef>();
            if (wr != null) { Select(Sel.Wall, wr.wallId); return; }
            var rr = c.GetComponentInParent<RoomRef>();
            if (rr != null) { Select(Sel.Room, rr.roomId); return; }
            var rf = c.GetComponentInParent<RoofRef>();
            if (rf != null) { Select(Sel.Roof, rf.roofId); return; }
            var carportRef = c.GetComponentInParent<CarportRef>();
            if (carportRef != null) { Select(Sel.Carport, carportRef.carportId); return; }
            var fenceRef = c.GetComponentInParent<FenceRef>();
            if (fenceRef != null) { Select(Sel.Fence, fenceRef.fenceId); return; }
            var gr = c.GetComponentInParent<GroundRef>();
            if (gr != null) { Select(Sel.Ground, gr.groundId); return; }
            Select(Sel.None, 0);
        }

        // =====================================================================
        // 壁
        // =====================================================================

        /// <summary>
        /// 位置を吸着させる: 既存の点 → 直角補正 → グリッド の順。
        /// exclude は吸着先から除く点 (ドラッグ中の点自身)。
        /// </summary>
        Vector2 Snap(Vector2 p, Vector2? from, Vector2? exclude = null)
        {
            if (FindNearPoint(p, 14f, out var near, exclude)) return near;
            Vector2 r = new Vector2(Mathf.Round(p.x / grid) * grid, Mathf.Round(p.y / grid) * grid);
            if (from.HasValue && orthoAssist)
            {
                Vector2 d = p - from.Value;
                float tan = Mathf.Tan(7f * Mathf.Deg2Rad);
                if (Mathf.Abs(d.y) < Mathf.Abs(d.x) * tan) r.y = from.Value.y;
                else if (Mathf.Abs(d.x) < Mathf.Abs(d.y) * tan) r.x = from.Value.x;
            }
            return r;
        }

        bool FindNearPoint(Vector2 p, float pixels, out Vector2 result, Vector2? exclude = null)
        {
            float radius = pixels * Ui.Scale * rig.WorldPerPixel;
            float best = radius * radius;
            bool found = false;
            Vector2 bestPoint = p;
            void Try(Vector2 q)
            {
                if (exclude.HasValue && (q - exclude.Value).sqrMagnitude < 1e-6f) return;
                float d = (q - p).sqrMagnitude;
                if (d < best) { best = d; bestPoint = q; found = true; }
            }
            foreach (var w in project.walls) if (w.floor == curFloor) { Try(w.a); Try(w.b); }
            foreach (var r in project.rooms) if (r.floor == curFloor) foreach (var q in r.points) Try(q);
            foreach (var q in roomPts) Try(q);
            if (chainActive) Try(chainStart);
            result = bestPoint;
            return found;
        }

        void MovePoint(Vector2 from, Vector2 to)
        {
            foreach (var w in project.walls)
            {
                if (w.floor != curFloor) continue;
                if ((w.a - from).sqrMagnitude < 1e-6f) w.a = to;
                if ((w.b - from).sqrMagnitude < 1e-6f) w.b = to;
            }
            foreach (var r in project.rooms)
                if (r.floor == curFloor)
                for (int i = 0; i < r.points.Count; i++)
                    if ((r.points[i] - from).sqrMagnitude < 1e-6f) r.points[i] = to;
        }

        void TapWall(Vector2 g)
        {
            Vector2 p = Snap(g, chainActive ? chainLast : (Vector2?)null);
            if (!chainActive)
            {
                chainActive = true;
                chainStart = chainLast = p;
                return;
            }
            if ((p - chainLast).magnitude < 0.02f) { EndChain(); return; }
            RecordUndo();
            project.walls.Add(new Wall
            {
                id = project.NewId(), floor = curFloor, a = chainLast, b = p, thickness = newWallThickness, height = newWallHeight,
                color = MaterialLibrary.Palette[1], pattern = (int)SurfacePattern.Fabric,
            });
            chainLast = p;
            Changed();
            if ((p - chainStart).magnitude < 0.02f) { EndChain(); Toast("壁を閉じました"); }
        }

        void EndChain()
        {
            chainActive = false;
        }

        // =====================================================================
        // 部屋
        // =====================================================================

        void TapRoom(Vector2 g)
        {
            Vector2 p = Snap(g, roomPts.Count > 0 ? roomPts[roomPts.Count - 1] : (Vector2?)null);
            if (roomPts.Count >= 3 && (p - roomPts[0]).magnitude < 0.02f) { FinishRoom(); return; }
            if (roomPts.Count > 0 && (p - roomPts[roomPts.Count - 1]).magnitude < 0.02f) return;
            roomPts.Add(p);
        }

        void FinishRoom()
        {
            if (roomPts.Count < 3) { Toast("3 点以上タップしてください"); return; }
            RecordUndo();
            var room = new Room
            {
                id = project.NewId(), floor = curFloor, name = newRoomName, pattern = (int)newRoomPattern,
                color = DefaultFloorColor(newRoomPattern), points = new List<Vector2>(roomPts),
            };
            project.rooms.Add(room);
            roomPts.Clear();
            Changed();
            Toast($"「{room.name}」を作りました ({room.Area:0.0}㎡)");
        }

        static Color DefaultFloorColor(SurfacePattern p)
        {
            switch (p)
            {
                case SurfacePattern.Wood: return MaterialLibrary.Palette[5];
                case SurfacePattern.Tatami: return new Color(0.85f, 0.85f, 0.62f);
                case SurfacePattern.Carpet: return MaterialLibrary.Palette[2];
                default: return MaterialLibrary.Palette[0];
            }
        }

        void AutoFloorFromWalls()
        {
            if (!project.walls.Exists(x => x.floor == curFloor)) { Toast("先にこの階の壁を描いてください"); return; }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var w in project.walls)
            {
                if (w.floor != curFloor) continue;
                minX = Mathf.Min(minX, w.a.x, w.b.x); maxX = Mathf.Max(maxX, w.a.x, w.b.x);
                minY = Mathf.Min(minY, w.a.y, w.b.y); maxY = Mathf.Max(maxY, w.a.y, w.b.y);
            }
            roomPts.Clear();
            roomPts.Add(new Vector2(minX, minY));
            roomPts.Add(new Vector2(maxX, minY));
            roomPts.Add(new Vector2(maxX, maxY));
            roomPts.Add(new Vector2(minX, maxY));
            FinishRoom();
        }

        // =====================================================================
        // 建具
        // =====================================================================

        static void OpeningDefaults(OpeningType t, out float width, out float height, out float sill)
        {
            switch (t)
            {
                case OpeningType.SlidingDoor: width = 1.6f; height = 2.0f; sill = 0f; break;
                case OpeningType.Window: width = 1.6f; height = 1.1f; sill = 0.9f; break;
                case OpeningType.TallWindow: width = 1.8f; height = 2.0f; sill = 0.05f; break;
                default: width = 0.8f; height = 2.0f; sill = 0f; break;
            }
        }

        static string OpeningName(OpeningType t)
        {
            switch (t)
            {
                case OpeningType.SlidingDoor: return "引き戸";
                case OpeningType.Window: return "腰窓";
                case OpeningType.TallWindow: return "掃き出し窓";
                case OpeningType.FoldingDoor: return "折れ戸";
                default: return "ドア";
            }
        }

        void TapOpening(Vector2 pos)
        {
            if (!RaycastScene(pos, out var hit)) { Toast("壁をタップしてください"); return; }
            var wr = hit.collider.GetComponentInParent<WallRef>();
            if (wr == null) { Toast("壁をタップしてください"); return; }
            var w = project.FindWall(wr.wallId);
            if (w == null) return;
            Vector2 h = new Vector2(hit.point.x, hit.point.z);
            float len = w.Length;
            float width = Mathf.Min(newOpWidth, len - 0.1f);
            if (width < 0.3f) { Toast("壁が短すぎます"); return; }
            float off = Vector2.Dot(h - w.a, w.Dir);
            off = Mathf.Round(off / 0.05f) * 0.05f;
            off = Mathf.Clamp(off, width * 0.5f + 0.05f, len - width * 0.5f - 0.05f);
            OpeningDefaults(newOpType, out _, out float height, out float sill);
            RecordUndo();
            w.openings.Add(new Opening { type = (int)newOpType, offset = off, width = width, height = height, sill = sill });
            Changed();
            Toast(OpeningName(newOpType) + "を付けました");
        }

        // =====================================================================
        // 下絵
        // =====================================================================

        void TapBackground(Vector2 g)
        {
            if (calibStep == 1) { calibA = g; calibStep = 2; Toast("2 点目をタップ"); }
            else if (calibStep == 2)
            {
                calibB = g;
                calibStep = 3;
                calibLength = Mathf.Max(0.1f, Mathf.Round(Vector2.Distance(calibA, calibB) * 100f) / 100f);
                Toast("実際の長さを入力して「適用」");
            }
        }

        void LoadBackgroundTexture(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) { builder.SetBackgroundTexture(null); return; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(bytes))
            {
                Toast("画像を読み込めませんでした (PNG/JPEG に対応)");
                return;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            builder.SetBackgroundTexture(tex);
        }

        void OnBackgroundPicked(byte[] bytes, string name)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(bytes))
            {
                Toast("画像を読み込めませんでした。PDF は画像 (PNG/JPEG) に変換してください。", 4f);
                return;
            }
            const int maxSize = 2048;
            if (tex.width > maxSize || tex.height > maxSize)
            {
                var small = Downscale(tex, maxSize);
                Destroy(tex);
                tex = small;
                bytes = tex.EncodeToJPG(88);
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            builder.SetBackgroundTexture(tex);
            bgBytes = bytes;
            bgImageChanged = true;

            RecordUndo();
            var bg = project.background;
            bg.hasImage = true;
            bg.visible = true;
            bg.width = bg.width > 0.5f ? bg.width : 10f;
            float h = bg.width * builder.BackgroundAspect;
            bg.origin = new Vector2(rig.target.x - bg.width * 0.5f, rig.target.z - h * 0.5f);
            SetView(ViewMode.Plan);
            Changed();
            calibStep = 1;
            Toast("縮尺を合わせます。長さがわかる線の 1 点目をタップ", 4f);
        }

        static Texture2D Downscale(Texture2D src, int max)
        {
            float k = max / (float)Mathf.Max(src.width, src.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k));
            int h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var dst = new Texture2D(w, h, TextureFormat.RGB24, true);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return dst;
        }

        void ApplyCalibration()
        {
            float measured = Vector2.Distance(calibA, calibB);
            if (measured < 1e-4f) { calibStep = 0; return; }
            float k = calibLength / measured;
            RecordUndo();
            var bg = project.background;
            bg.width *= k;
            bg.origin = calibA + (bg.origin - calibA) * k;
            calibStep = 0;
            Changed();
            Toast($"縮尺を合わせました (画像の幅 {bg.width:0.00} m)");
        }

        // =====================================================================
        // 家具
        // =====================================================================

        void AddFurniture(FurnitureDef def)
        {
            RecordUndo();
            Vector2 p = new Vector2(rig.target.x, rig.target.z);
            if (rig.mode == ViewMode.Walk)
            {
                var f = rig.transform.forward; f.y = 0;
                var e = rig.eye + f.normalized * 2f;
                p = new Vector2(e.x, e.z);
            }
            p = new Vector2(Mathf.Round(p.x / 0.05f) * 0.05f, Mathf.Round(p.y / 0.05f) * 0.05f);
            var item = new FurnitureItem { id = project.NewId(), floor = curFloor, type = def.id, pos = p, rotation = 0f, color = def.defaultColor };
            project.furniture.Add(item);
            Changed();
            Select(Sel.Furniture, item.id);
            Toast(def.name + "を置きました。ドラッグで移動できます");
        }

        void RotateFurniture(float deg)
        {
            var f = SelFurniture;
            if (f == null) return;
            RecordUndo();
            f.rotation = Mathf.Repeat(f.rotation + deg, 360f);
            Changed();
        }

        void DeleteSelection()
        {
            switch (selKind)
            {
                case Sel.Furniture:
                    RecordUndo();
                    project.furniture.RemoveAll(f => f.id == selId);
                    break;
                case Sel.Wall:
                    RecordUndo();
                    project.walls.RemoveAll(w => w.id == selId);
                    break;
                case Sel.Room:
                    RecordUndo();
                    project.rooms.RemoveAll(r => r.id == selId);
                    break;
                case Sel.Roof:
                    RecordUndo();
                    project.roofs.RemoveAll(r => r.id == selId);
                    break;
                case Sel.Ground:
                    RecordUndo();
                    project.ground.RemoveAll(g => g.id == selId);
                    break;
                case Sel.Fence:
                    RecordUndo();
                    project.fences.RemoveAll(f => f.id == selId);
                    break;
                case Sel.Carport:
                    RecordUndo();
                    project.carports.RemoveAll(cp => cp.id == selId);
                    break;
                case Sel.Opening:
                {
                    var w = SelWall;
                    if (w == null || selIndex >= w.openings.Count) return;
                    RecordUndo();
                    w.openings.RemoveAt(selIndex);
                    break;
                }
                default:
                    return;
            }
            selKind = Sel.None;
            Changed();
            Toast("削除しました");
        }

        // =====================================================================
        // 表示切り替え・ツール切り替え
        // =====================================================================

        void SetView(ViewMode m)
        {
            if (rig.mode == m) return;
            rig.SetMode(m);
            if (m == ViewMode.Walk) panelCollapsed = true;
            Rebuild();
        }

        void SetTool(Tool t)
        {
            if (tool == t) { panelCollapsed = !panelCollapsed; return; }
            tool = t;
            panelCollapsed = false;
            panelScroll = Vector2.zero;
            EndChain();
            roomPts.Clear();
            calibStep = 0;
            bgMoveMode = false;
            confirmNew = false;
            if (t != Tool.View && t != Tool.Furniture) selKind = Sel.None;
            if (roofView && (t == Tool.Wall || t == Tool.Room || t == Tool.Opening || t == Tool.Background))
            {
                // 屋根の下では描けないので、いちばん上の階の表示に戻す
                roofView = false;
                Rebuild();
                Toast(project.levels[curFloor].name + " を表示しています");
            }
            if (t == Tool.Furniture && selKind != Sel.Furniture) selKind = Sel.None;
            if (t == Tool.Wall || t == Tool.Room || t == Tool.Background) SetView(ViewMode.Plan);
            if (t == Tool.Opening && rig.mode == ViewMode.Walk) SetView(ViewMode.Plan);
        }

        // =====================================================================
        // 作図中の線
        // =====================================================================

        void DrawOverlay()
        {
            lines.Begin();
            bool plan = rig.mode == ViewMode.Plan;
            float y = plan ? PlanY : E(curFloor) + 0.06f;
            float px = rig.WorldPerPixel * Ui.Scale;
            Color accent = Ui.Accent;
            Color pointC = new Color(1f, 0.45f, 0.1f);
            Vector3 V(Vector2 p, float yy) => new Vector3(p.x, yy, p.y);

            // 壁ツール: 端点の表示と作図中の線
            if (tool == Tool.Wall)
            {
                if (plan)
                {
                    var seen = new HashSet<Vector2>();
                    foreach (var w in project.walls)
                    {
                        if (w.floor != curFloor) continue;
                        if (seen.Add(w.a)) lines.Circle(V(w.a, y), 5f * px, new Color(0.2f, 0.2f, 0.2f, 0.7f), 1.5f * px, 12);
                        if (seen.Add(w.b)) lines.Circle(V(w.b, y), 5f * px, new Color(0.2f, 0.2f, 0.2f, 0.7f), 1.5f * px, 12);
                    }
                }
                if (chainActive)
                {
                    lines.Circle(V(chainStart, y), 7f * px, pointC, 2.5f * px);
                    lines.Circle(V(chainLast, y), 6f * px, accent, 2.5f * px);
                    if (hasHover) lines.Line(V(chainLast, y), V(hoverPoint, y), accent, 3f * px);
                }
                if (hasHover) lines.Circle(V(hoverPoint, y), 6f * px, accent, 2f * px);
            }

            // 部屋ツール
            if (tool == Tool.Room)
            {
                if (roomPts.Count > 0)
                {
                    var pts = new List<Vector3>();
                    foreach (var p in roomPts) pts.Add(V(p, y));
                    if (hasHover) pts.Add(V(hoverPoint, y));
                    lines.Line(pts, new Color(0.1f, 0.6f, 0.3f), 3f * px);
                    foreach (var p in roomPts) lines.Circle(V(p, y), 5f * px, new Color(0.1f, 0.6f, 0.3f), 2f * px);
                    lines.Circle(V(roomPts[0], y), 8f * px, pointC, 2.5f * px);
                }
                if (hasHover) lines.Circle(V(hoverPoint, y), 6f * px, new Color(0.1f, 0.6f, 0.3f), 2f * px);
            }

            // 下絵の縮尺合わせ
            if (tool == Tool.Background && calibStep >= 2)
            {
                lines.Circle(V(calibA, y), 7f * px, pointC, 2.5f * px);
                if (calibStep >= 3)
                {
                    lines.Circle(V(calibB, y), 7f * px, pointC, 2.5f * px);
                    lines.Line(V(calibA, y), V(calibB, y), pointC, 3f * px);
                }
            }

            // 選択枠
            DrawSelection(plan, px);
            lines.End();
        }

        void DrawSelection(bool plan, float px)
        {
            Color c = Ui.Accent;
            float width = 3f * px;
            switch (selKind)
            {
                case Sel.Wall:
                {
                    var w = SelWall;
                    if (w == null) break;
                    float y = plan ? PlanY : E(w.floor) + w.height + 0.02f;
                    if (wallCut && !plan && w.floor == curFloor) y = E(w.floor) + Mathf.Min(w.height, 1.0f) + 0.02f;
                    lines.Line(WallOutline(w, 0f, w.Length, y), c, width, true);
                    break;
                }
                case Sel.Opening:
                {
                    var w = SelWall;
                    var o = SelOpening;
                    if (w == null || o == null) break;
                    float y = plan ? PlanY : E(w.floor) + 0.06f;
                    lines.Line(WallOutline(w, o.offset - o.width * 0.5f, o.offset + o.width * 0.5f, y, 0.06f), c, width, true);
                    break;
                }
                case Sel.Room:
                {
                    var r = SelRoom;
                    if (r == null) break;
                    float y = plan ? PlanY : E(r.floor) + HomeBuilder.FloorTop + 0.02f;
                    var pts = new List<Vector3>();
                    foreach (var p in r.points) pts.Add(new Vector3(p.x, y, p.y));
                    lines.Line(pts, c, width, true);
                    break;
                }
                case Sel.Roof:
                {
                    var rf = SelectedRoof;
                    if (rf == null) break;
                    var pts = new List<Vector3>();
                    foreach (var p in rf.points) pts.Add(new Vector3(p.x, rf.BottomAt(p) + rf.thickness + 0.03f, p.y));
                    lines.Line(pts, c, width, true);
                    break;
                }
                case Sel.Ground:
                {
                    var g = SelectedGround;
                    if (g == null) break;
                    float y = plan ? PlanY : g.height + 0.04f;
                    var pts = new List<Vector3>();
                    foreach (var p in g.points) pts.Add(new Vector3(p.x, y, p.y));
                    lines.Line(pts, c, width, true);
                    break;
                }
                case Sel.Fence:
                {
                    var fc = SelectedFence;
                    if (fc == null) break;
                    float y = plan ? PlanY : fc.blockHeight + fc.fenceHeight + 0.03f;
                    var pts = new List<Vector3>();
                    foreach (var p in fc.points) pts.Add(new Vector3(p.x, y, p.y));
                    lines.Line(pts, c, width, false);
                    break;
                }
                case Sel.Carport:
                {
                    var cp = SelectedCarport;
                    if (cp == null) break;
                    float y = plan ? PlanY : cp.height + 0.2f;
                    var rot = Quaternion.Euler(0f, cp.rotation, 0f);
                    var ctr = new Vector3(cp.center.x, y, cp.center.y);
                    float hw = cp.width * 0.5f, hd = cp.depth * 0.5f;
                    var pts = new List<Vector3>
                    {
                        ctr + rot * new Vector3(-hw, 0f, -hd), ctr + rot * new Vector3(hw, 0f, -hd),
                        ctr + rot * new Vector3(hw, 0f, hd), ctr + rot * new Vector3(-hw, 0f, hd),
                    };
                    lines.Line(pts, c, width, true);
                    break;
                }
                case Sel.Furniture:
                {
                    var f = SelFurniture;
                    var def = f != null ? FurnitureCatalog.Get(f.type) : null;
                    if (def == null) break;
                    float y = plan ? PlanY : HomeBuilder.FurnitureBaseY(project, f) + 0.02f;
                    var rot = Quaternion.Euler(0, f.rotation, 0);
                    var fsz = FurnitureCatalog.SizeOf(def, f);
                    float hx = fsz.x * 0.5f + 0.03f, hz = fsz.z * 0.5f + 0.03f;
                    var center = new Vector3(f.pos.x, y, f.pos.y);
                    var pts = new[]
                    {
                        center + rot * new Vector3(-hx, 0, -hz), center + rot * new Vector3(hx, 0, -hz),
                        center + rot * new Vector3(hx, 0, hz), center + rot * new Vector3(-hx, 0, hz),
                    };
                    lines.Line(pts, c, width, true);
                    // 正面を示す印
                    lines.Line(center + rot * new Vector3(0, 0, hz), center + rot * new Vector3(0, 0, hz + 0.15f), c, width);
                    break;
                }
            }
        }

        static Vector3[] WallOutline(Wall w, float s, float e, float y, float extra = 0f)
        {
            Vector2 d = w.Dir;
            Vector2 n = new Vector2(-d.y, d.x) * (w.thickness * 0.5f + extra);
            Vector2 a = w.a + d * s, b = w.a + d * e;
            return new[]
            {
                new Vector3(a.x + n.x, y, a.y + n.y), new Vector3(b.x + n.x, y, b.y + n.y),
                new Vector3(b.x - n.x, y, b.y - n.y), new Vector3(a.x - n.x, y, a.y - n.y),
            };
        }

        // =====================================================================
        // 画面 (IMGUI)
        // =====================================================================

        /// <summary>階のデータが空 (古いデータ・Play 中のスクリプト再読み込み) でも落ちないようにする。</summary>
        void EnsureFloorState()
        {
            if (project == null) project = new HomeProject();
            if (project.levels == null || project.levels.Count == 0) project.EnsureLevels();
            curFloor = Mathf.Clamp(curFloor, 0, project.levels.Count - 1);
        }

        void OnGUI()
        {
            EnsureFloorState();
            Ui.Init();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Ui.Scale, Ui.Scale, 1f));
            DrawWorldLabels();
            DrawTopBar();
            DrawViewBar();
            DrawFloorBar();
            DrawPanel();
            DrawMovePad();
            DrawToast();
        }

        Vector2 ToGui(Vector3 world, out bool visible)
        {
            Vector3 s = rig.cam.WorldToScreenPoint(world);
            visible = s.z > 0f;
            return new Vector2(s.x / Ui.Scale, (Screen.height - s.y) / Ui.Scale);
        }

        void LabelAt(Vector3 world, string text, GUIStyle style)
        {
            var p = ToGui(world, out bool vis);
            if (!vis) return;
            var size = style.CalcSize(new GUIContent(text));
            GUI.Label(new Rect(p.x - size.x * 0.5f, p.y - size.y * 0.5f, size.x, size.y), text, style);
        }

        void DrawWorldLabels()
        {
            if (rig.mode == ViewMode.Walk) return;
            bool plan = rig.mode == ViewMode.Plan;
            // 部屋の名前と広さ
            foreach (var r in project.rooms)
            {
                if (r.points.Count < 3) continue;
                if (r.floor != curFloor || roofView || !showRoomLabels) continue; // 今の階の部屋だけ名前を出す (屋根表示中は出さない)
                var c = r.Centroid;
                float area = r.Area;
                LabelAt(new Vector3(c.x, plan ? PlanY - 0.2f : E(r.floor) + 0.1f, c.y), $"{r.name}\n{area:0.0}㎡ ({area / 1.62f:0.0}畳)", Ui.tag);
            }
            // 壁の長さ (平面図で壁ツール中、または壁を選択中)
            if (plan && (tool == Tool.Wall || selKind == Sel.Wall))
            {
                foreach (var w in project.walls)
                {
                    if (tool != Tool.Wall && w.id != selId) continue;
                    if (w.floor != curFloor) continue;
                    var m = (w.a + w.b) * 0.5f;
                    LabelAt(new Vector3(m.x, PlanY - 0.2f, m.y), $"{w.Length:0.00}m", Ui.tag);
                }
            }
            if (tool == Tool.Wall && chainActive && hasHover)
            {
                var m = (chainLast + hoverPoint) * 0.5f;
                LabelAt(new Vector3(m.x, PlanY - 0.2f, m.y), $"{Vector2.Distance(chainLast, hoverPoint):0.00}m", Ui.tag);
            }
            if (tool == Tool.Background && calibStep == 3)
            {
                var m = (calibA + calibB) * 0.5f;
                LabelAt(new Vector3(m.x, PlanY - 0.2f, m.y), $"→ {calibLength:0.00}m", Ui.tag);
            }
        }

        static readonly (Tool tool, string label)[] ToolButtons =
        {
            (Tool.View, "見る"), (Tool.Background, "下絵"),
            (Tool.Opening, "ドア窓"), (Tool.Furniture, "家具"), (Tool.File, "保存"),
        };

        void DrawTopBar()
        {
            GUI.Box(topRect, GUIContent.none, Ui.panel);
            bool narrow = Ui.Narrow;
            GUILayout.BeginArea(new Rect(topRect.x + 6, topRect.y + 6, topRect.width - 12, topRect.height - 12));
            if (narrow)
            {
                GUILayout.BeginHorizontal();
                float bw = (topRect.width - 12 - ToolButtons.Length * 6) / ToolButtons.Length;
                foreach (var (t, label) in ToolButtons)
                    if (GUILayout.Button(label, tool == t ? Ui.tabOn : Ui.tab, GUILayout.Width(bw))) SetTool(t);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("HomeMake", Ui.title, GUILayout.Height(34));
                GUILayout.FlexibleSpace();
                if (Ui.Button("← 戻す", false, GUILayout.Width(86))) Undo();
                if (Ui.Button("進む →", false, GUILayout.Width(86))) Redo();
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("HomeMake", Ui.title, GUILayout.Height(40), GUILayout.Width(110));
                foreach (var (t, label) in ToolButtons)
                    if (GUILayout.Button(label, tool == t ? Ui.tabOn : Ui.tab, GUILayout.Width(76))) SetTool(t);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("← 戻す", Ui.tab, GUILayout.Width(86))) Undo();
                if (GUILayout.Button("進む →", Ui.tab, GUILayout.Width(86))) Redo();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
        }

        void DrawViewBar()
        {
            GUI.Box(viewRect, GUIContent.none, Ui.panel);
            GUILayout.BeginArea(new Rect(viewRect.x + 4, viewRect.y + 4, viewRect.width - 8, viewRect.height - 8));
            GUILayout.BeginHorizontal();
            if (Ui.Button("平面図", rig.mode == ViewMode.Plan)) SetView(ViewMode.Plan);
            if (Ui.Button("3D", rig.mode == ViewMode.Orbit)) SetView(ViewMode.Orbit);
            if (Ui.Button("歩く", rig.mode == ViewMode.Walk)) SetView(ViewMode.Walk);
            if (Ui.Button("壁を低く", wallCut))
            {
                wallCut = !wallCut;
                Rebuild();
            }
            if (Ui.Button("部屋名", showRoomLabels)) showRoomLabels = !showRoomLabels;
            if (Ui.Button("全体")) FrameAll();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawFloorBar()
        {
            GUI.Box(floorRect, GUIContent.none, Ui.panel);
            GUILayout.BeginArea(new Rect(floorRect.x + 4, floorRect.y + 4, floorRect.width - 8, floorRect.height - 8));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < project.levels.Count; i++)
                if (Ui.Button(project.levels[i].name, i == curFloor && !roofView, GUILayout.Width(50))) SetFloor(i);
            if (HasRoofs && Ui.Button("屋根", roofView, GUILayout.Width(50))) SetRoofView();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawMovePad()
        {
            var r = padRect;
            GUI.Box(r, GUIContent.none, Ui.panel);
            float b = 46f, cx = r.x + r.width * 0.5f, cy = r.y + r.height * 0.5f;
            bool rep = Event.current.type == EventType.Repaint;
            if (GUI.RepeatButton(new Rect(cx - b * 0.5f, cy - b * 1.5f + 2, b, b), "▲", Ui.iconButton) && rep) walkHold.y += 1;
            if (GUI.RepeatButton(new Rect(cx - b * 0.5f, cy + b * 0.5f - 2, b, b), "▼", Ui.iconButton) && rep) walkHold.y -= 1;
            if (GUI.RepeatButton(new Rect(cx - b * 1.5f + 2, cy - b * 0.5f, b, b), "◀", Ui.iconButton) && rep) walkHold.x -= 1;
            if (GUI.RepeatButton(new Rect(cx + b * 0.5f - 2, cy - b * 0.5f, b, b), "▶", Ui.iconButton) && rep) walkHold.x += 1;
        }

        void DrawToast()
        {
            if (string.IsNullOrEmpty(toastText) || Time.unscaledTime > toastUntil) return;
            var size = Ui.toast.CalcHeight(new GUIContent(toastText), Mathf.Min(420f, Ui.W - 40f));
            float w = Mathf.Min(420f, Ui.W - 40f);
            GUI.Label(new Rect(Ui.W * 0.5f - w * 0.5f, toastRect.y - size + 40f, w, size), toastText, Ui.toast);
        }

        // ---------------- パネル ----------------

        void DrawPanel()
        {
            GUI.Box(panelRect, GUIContent.none, Ui.panel);
            var inner = new Rect(panelRect.x + 10, panelRect.y + 6, panelRect.width - 20, panelRect.height - 12);
            GUILayout.BeginArea(inner);
            GUILayout.BeginHorizontal();
            GUILayout.Label(PanelTitle(), Ui.title, GUILayout.Height(30));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(panelCollapsed ? "▲ 開く" : "▼ 閉じる", Ui.button, GUILayout.Width(92))) panelCollapsed = !panelCollapsed;
            GUILayout.EndHorizontal();
            if (!panelCollapsed)
            {
                panelScroll = GUILayout.BeginScrollView(panelScroll, false, false);
                float cw = inner.width - 22f;
                GUILayout.BeginVertical(GUILayout.Width(cw));
                switch (tool)
                {
                    case Tool.View: PanelView(cw); break;
                    case Tool.Background: PanelBackground(cw); break;
                    case Tool.Wall: PanelWall(cw); break;
                    case Tool.Room: PanelRoom(cw); break;
                    case Tool.Opening: PanelOpening(cw); break;
                    case Tool.Furniture: PanelFurniture(cw); break;
                    case Tool.File: PanelFile(cw); break;
                }
                GUILayout.EndVertical();
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }

        string PanelTitle()
        {
            switch (tool)
            {
                case Tool.Background: return "下絵 (図面の画像)";
                case Tool.Wall: return "壁を描く";
                case Tool.Room: return "部屋 (床) を描く";
                case Tool.Opening: return "ドア・窓を付ける";
                case Tool.Furniture: return "家具";
                case Tool.File: return "保存・読み込み";
                default:
                    switch (selKind)
                    {
                        case Sel.Wall: return "壁";
                        case Sel.Opening: return SelOpening != null ? OpeningName(SelOpening.Type) : "建具";
                        case Sel.Room: return SelRoom != null ? SelRoom.name : "部屋";
                        case Sel.Furniture: return SelFurniture != null ? (FurnitureCatalog.Get(SelFurniture.type)?.name ?? "家具") : "家具";
                        case Sel.Roof: return "屋根";
                        case Sel.Ground: return SelectedGround != null ? SelectedGround.name : "地面";
                        case Sel.Fence: return "塀";
                        case Sel.Carport: return "カーポート";
                        default: return "見る・選ぶ";
                    }
            }
        }

        // 複数のボタンを横幅に合わせて折り返して並べる。押されたものの番号を返す。
        static int ChipGrid(IList<string> labels, int selected, float width, float minW = 78f)
        {
            int result = -1;
            int perRow = Mathf.Max(2, Mathf.FloorToInt(width / (minW + 6f)));
            float bw = (width - perRow * 6f) / perRow;
            for (int i = 0; i < labels.Count; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                if (GUILayout.Button(labels[i], i == selected ? Ui.buttonOn : Ui.button, GUILayout.Width(bw))) result = i;
                if (i % perRow == perRow - 1 || i == labels.Count - 1) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); }
            }
            return result;
        }

        static string[] PatternLabels(SurfacePattern[] pats)
        {
            var l = new string[pats.Length];
            for (int i = 0; i < pats.Length; i++) l[i] = MaterialLibrary.PatternName(pats[i]);
            return l;
        }

        void PanelView(float w)
        {
            switch (selKind)
            {
                case Sel.Wall: PanelSelectedWall(w); return;
                case Sel.Opening: PanelSelectedOpening(w); return;
                case Sel.Room: PanelSelectedRoom(w); return;
                case Sel.Furniture: PanelSelectedFurniture(w); return;
                case Sel.Roof: PanelSelectedRoof(w); return;
                case Sel.Ground: PanelSelectedGround(w); return;
                case Sel.Fence: PanelSelectedFence(w); return;
                case Sel.Carport: PanelSelectedCarport(w); return;
            }
            GUILayout.Label("壁・床・ドア・窓・家具をタップすると、色や大きさを変えられます。", Ui.label);
            Ui.Space();
            GUILayout.Label("操作方法", Ui.title);
            GUILayout.Label("・1本指 (左ドラッグ): 3D では回転、平面図では移動\n・2本指 (右ドラッグ): 移動\n・ピンチ (ホイール): 拡大・縮小\n・下の「歩く」で室内を歩いて見られます", Ui.small);
            Ui.Space();
            int nw = project.walls.FindAll(x => x.floor == curFloor).Count;
            int nr = project.rooms.FindAll(x => x.floor == curFloor).Count;
            int nf = project.furniture.FindAll(x => x.floor == curFloor).Count;
            GUILayout.Label($"{project.levels[curFloor].name}: 壁 {nw} / 部屋 {nr} / 家具 {nf}", Ui.small);
            Ui.Space();
            if (project.background.hasImage)
            {
                bool show3d = GUILayout.Toggle(builder.showBackgroundIn3D, " 3D でも下絵を表示", Ui.label);
                if (show3d != builder.showBackgroundIn3D) { builder.showBackgroundIn3D = show3d; builder.UpdateBackground(project.background); }
            }
        }

        void PanelSelectedWall(float w)
        {
            var wall = SelWall;
            if (wall == null) return;
            GUILayout.Label($"長さ {wall.Length:0.00} m", Ui.label);
            Ui.Space(4);
            HomeBuilder.ExteriorSides(project, wall, out bool outPlus, out bool outMinus);
            if (outPlus || outMinus)
            {
                var cur = ExteriorFinishes.Get(string.IsNullOrEmpty(wall.exterior) ? project.exteriorFinish : wall.exterior);
                GUILayout.Label($"外壁: {(cur != null ? $"{cur.series} {cur.name} ({cur.id})" : "-")}", Ui.label);
                GUILayout.Label("家全体の外壁 (ハイドロテクトタイル)", Ui.small);
                var hts = ExteriorFinishes.OfSeries(ExteriorFinishes.Hydrotect);
                int hi = ChipGrid(hts.ConvertAll(f => f.name).ToArray(), hts.FindIndex(f => f.id == project.exteriorFinish), w, 96f);
                if (hi >= 0) { RecordUndo(); project.exteriorFinish = hts[hi].id; Changed(); }
                GUILayout.Label("この壁だけ変える (アクセント: グレイスタイル)", Ui.small);
                var grs = ExteriorFinishes.OfSeries(ExteriorFinishes.Grace);
                int gi = ChipGrid(grs.ConvertAll(f => f.name).ToArray(), grs.FindIndex(f => f.id == wall.exterior), w, 96f);
                if (gi >= 0) { RecordUndo(); wall.exterior = grs[gi].id; Changed(); }
                if (!string.IsNullOrEmpty(wall.exterior) && Ui.Button("この壁を家全体の外壁に戻す")) { RecordUndo(); wall.exterior = ""; Changed(); }
                Ui.Space(4);
            }
            GUILayout.Label("室内側の色", Ui.small);
            var c = Ui.Swatches(wall.color, w);
            if (c.HasValue) { RecordUndo(); wall.color = c.Value; Changed(); }
            GUILayout.Label("室内側の仕上げ", Ui.small);
            var pats = MaterialLibrary.WallPatterns;
            int pi = ChipGrid(PatternLabels(pats), Array.IndexOf(pats, (SurfacePattern)wall.pattern), w);
            if (pi >= 0) { RecordUndo(); wall.pattern = (int)pats[pi]; Changed(); }
            Ui.Space(4);
            float t = wall.thickness, h = wall.height;
            if (Ui.Stepper("厚さ", ref t, 0.01f, 0.05f, 0.5f)) { RecordUndo(); wall.thickness = t; Changed(); }
            if (Ui.Stepper("高さ", ref h, 0.05f, 0.3f, 6f)) { RecordUndo(); wall.height = h; Changed(); }
            Ui.Space(4);
            if (Ui.Button("この色と仕上げをすべての壁に"))
            {
                RecordUndo();
                foreach (var x in project.walls) { x.color = wall.color; x.pattern = wall.pattern; }
                Changed();
                Toast("すべての壁に適用しました");
            }
            if (Ui.Button("この壁を削除")) DeleteSelection();
        }

        void PanelSelectedOpening(float w)
        {
            var wall = SelWall;
            var o = SelOpening;
            if (wall == null || o == null) return;
            string[] types = { "ドア", "引き戸", "腰窓", "掃き出し窓", "折れ戸" };
            int ti = ChipGrid(types, o.type, w, 70f);
            if (ti >= 0 && ti != o.type)
            {
                RecordUndo();
                o.type = ti;
                OpeningDefaults((OpeningType)ti, out _, out o.height, out o.sill);
                Changed();
            }
            float width = o.width, height = o.height, sill = o.sill, off = o.offset;
            float len = wall.Length;
            if (Ui.Stepper("幅", ref width, 0.05f, 0.3f, Mathf.Max(0.3f, len - 0.1f))) { RecordUndo(); o.width = width; Changed(); }
            if (Ui.Stepper("高さ", ref height, 0.05f, 0.2f, wall.height)) { RecordUndo(); o.height = height; Changed(); }
            if (Ui.Stepper("床からの高さ", ref sill, 0.05f, 0f, Mathf.Max(0f, wall.height - 0.2f))) { RecordUndo(); o.sill = sill; Changed(); }
            if (Ui.Stepper("位置", ref off, 0.05f, o.width * 0.5f, Mathf.Max(o.width * 0.5f, len - o.width * 0.5f))) { RecordUndo(); o.offset = off; Changed(); }
            if (o.Type == OpeningType.Door || o.Type == OpeningType.FoldingDoor)
            {
                Ui.Space(4);
                if (Ui.Button("開く向きを反対にする")) { RecordUndo(); o.flip = !o.flip; Changed(); }
                if (Ui.Button("蝶番を反対側にする")) { RecordUndo(); o.hingeEnd = !o.hingeEnd; Changed(); }
                if (Ui.Button(o.glass ? "扉: 半透明 → ふつうの扉にする" : "扉: ふつう → 半透明にする")) { RecordUndo(); o.glass = !o.glass; Changed(); }
            }
            if (o.Type == OpeningType.SlidingDoor)
            {
                Ui.Space(4);
                GUILayout.Label("引き戸の種類", Ui.small);
                string[] styles = { "インセット", "アウトセット", "スリットスライダー" };
                int si = ChipGrid(styles, o.slideStyle, w, 110f);
                if (si >= 0 && si != o.slideStyle) { RecordUndo(); o.slideStyle = si; Changed(); }
                if (Ui.Button("扉を壁の反対の面にする")) { RecordUndo(); o.flip = !o.flip; Changed(); }
                if ((SlideStyle)o.slideStyle != SlideStyle.SlitSlider && Ui.Button("開ける向きを反対にする")) { RecordUndo(); o.slideToEnd = !o.slideToEnd; Changed(); }
            }
            Ui.Space(4);
            if (Ui.Button("削除")) DeleteSelection();
        }

        void PanelSelectedRoom(float w)
        {
            var r = SelRoom;
            if (r == null) return;
            GUILayout.Label($"広さ {r.Area:0.00} ㎡ ({r.Area / 1.62f:0.0} 畳)", Ui.label);
            GUILayout.Label("名前", Ui.small);
            int ni = ChipGrid(RoomNames, Array.IndexOf(RoomNames, r.name), w, 70f);
            if (ni >= 0) { RecordUndo(); r.name = RoomNames[ni]; Changed(); }
            Ui.Space(4);
            GUILayout.Label("床材", Ui.small);
            var pats = MaterialLibrary.FloorPatterns;
            int pi = ChipGrid(PatternLabels(pats), Array.IndexOf(pats, (SurfacePattern)r.pattern), w);
            if (pi >= 0) { RecordUndo(); r.finish = ""; r.pattern = (int)pats[pi]; r.color = DefaultFloorColor(pats[pi]); Changed(); }
            GUILayout.Label("色", Ui.small);
            var c = Ui.Swatches(r.color, w);
            if (c.HasValue) { RecordUndo(); r.finish = ""; r.color = c.Value; Changed(); }
            string rf = r.finish;
            GUILayout.Label("フローリング (モクリア)", Ui.small);
            var mqs = ExteriorFinishes.OfSeries(ExteriorFinishes.Moqulia);
            int mi = ChipGrid(mqs.ConvertAll(f => f.name.Replace("・ウォールナット", "")).ToArray(), mqs.FindIndex(f => f.id == rf), w, 80f);
            if (mi >= 0 && mqs[mi].id != rf) { RecordUndo(); r.finish = mqs[mi].id; r.pattern = (int)SurfacePattern.Wood; Changed(); }
            if (GraceTileChips(ref rf, w)) { RecordUndo(); r.finish = rf; Changed(); }
            Ui.Space(4);
            if (Ui.Button("この部屋 (床) を削除")) DeleteSelection();
        }

        void PanelSelectedGround(float w)
        {
            var g = SelectedGround;
            if (g == null) return;
            GUILayout.Label($"広さ {g.Area:0.00} ㎡ ({g.Area / 3.30579f:0.0} 坪)", Ui.label);
            GUILayout.Label("色", Ui.small);
            var c = Ui.Swatches(g.color, w);
            if (c.HasValue) { RecordUndo(); g.finish = ""; g.color = c.Value; Changed(); }
            GUILayout.Label("仕上げ", Ui.small);
            var pats = MaterialLibrary.FloorPatterns;
            int pi = ChipGrid(PatternLabels(pats), Array.IndexOf(pats, (SurfacePattern)g.pattern), w);
            if (pi >= 0) { RecordUndo(); g.finish = ""; g.pattern = (int)pats[pi]; Changed(); }
            string gf = g.finish;
            if (GraceTileChips(ref gf, w)) { RecordUndo(); g.finish = gf; Changed(); }
            Ui.Space(4);
            if (Ui.Button("この区画を削除")) DeleteSelection();
        }

        /// <summary>グレイスタイル (ポーチ・玄関土間) の色を選ぶチップ。選ばれたら true。</summary>
        bool GraceTileChips(ref string finish, float w)
        {
            GUILayout.Label("グレイスタイル (300×600)", Ui.small);
            var grs = ExteriorFinishes.OfSeries(ExteriorFinishes.Grace);
            string cur = finish;
            int gi = ChipGrid(grs.ConvertAll(f => f.name).ToArray(), grs.FindIndex(f => f.id == cur), w, 96f);
            if (gi < 0 || grs[gi].id == finish) return false;
            finish = grs[gi].id;
            return true;
        }

        void PanelSelectedFence(float w)
        {
            var fc = SelectedFence;
            if (fc == null) return;
            GUILayout.Label($"長さ {fc.Length:0.00} m", Ui.label);
            float bh = fc.blockHeight, fh = fc.fenceHeight;
            if (Ui.Stepper("ブロック", ref bh, 0.1f, 0f, 2.0f)) { RecordUndo(); fc.blockHeight = bh; Changed(); }
            if (Ui.Stepper("フェンス", ref fh, 0.1f, 0f, 2.0f)) { RecordUndo(); fc.fenceHeight = fh; Changed(); }
            GUILayout.Label("ブロックの色", Ui.small);
            var c = Ui.Swatches(fc.blockColor, w);
            if (c.HasValue) { RecordUndo(); fc.blockColor = c.Value; Changed(); }
            GUILayout.Label("フェンスの色", Ui.small);
            c = Ui.Swatches(fc.fenceColor, w);
            if (c.HasValue) { RecordUndo(); fc.fenceColor = c.Value; Changed(); }
            Ui.Space(4);
            if (Ui.Button("この塀を削除")) DeleteSelection();
        }

        static readonly string[] CarportRoofNames = { "ブルースモーク", "かすみ" };
        static readonly Color[] CarportRoofColors = { new Color(0.42f, 0.55f, 0.68f, 0.45f), new Color(0.9f, 0.92f, 0.93f, 0.55f) };

        void PanelSelectedCarport(float w)
        {
            var cp = SelectedCarport;
            if (cp == null) return;
            GUILayout.Label($"幅 {cp.width:0.00} m × 奥行 {cp.depth:0.00} m", Ui.label);
            float h = cp.height, cw = cp.width, cd = cp.depth;
            if (Ui.Stepper("高さ", ref h, 0.25f, 2.0f, 3.0f)) { RecordUndo(); cp.height = h; Changed(); }
            if (Ui.Stepper("幅", ref cw, 0.1f, 2.4f, 10f)) { RecordUndo(); cp.width = cw; Changed(); }
            if (Ui.Stepper("奥行", ref cd, 0.1f, 2.4f, 8f)) { RecordUndo(); cp.depth = cd; Changed(); }
            GUILayout.Label("屋根材 (ポリカーボネート)", Ui.small);
            int cur = Array.FindIndex(CarportRoofColors, x => x == cp.roofColor);
            int pick = ChipGrid(CarportRoofNames, cur, w);
            if (pick >= 0 && pick != cur) { RecordUndo(); cp.roofColor = CarportRoofColors[pick]; Changed(); }
            GUILayout.Label("柱・枠の色", Ui.small);
            var c = Ui.Swatches(cp.frameColor, w);
            if (c.HasValue) { RecordUndo(); cp.frameColor = c.Value; Changed(); }
            Ui.Space(4);
            if (Ui.Button("このカーポートを削除")) DeleteSelection();
        }

        void PanelSelectedRoof(float w)
        {
            var r = SelectedRoof;
            if (r == null) return;
            GUILayout.Label($"勾配 {r.pitch * 10f:0.#}/10 ・ 低い側の高さ {r.height:0.00} m", Ui.small);
            if (Ui.Button(r.solar ? "太陽光パネル一体型 → ふつうの屋根にする" : "ふつうの屋根 → 太陽光パネル一体型にする")) { RecordUndo(); r.solar = !r.solar; Changed(); }
            GUILayout.Label("色", Ui.small);
            var c = Ui.Swatches(r.color, w);
            if (c.HasValue) { RecordUndo(); r.color = c.Value; Changed(); }
            Ui.Space(4);
            GUILayout.Label("中を見るときは、下の「1F」「2F」を選ぶと屋根が隠れます。", Ui.small);
            if (Ui.Button("この屋根を削除")) DeleteSelection();
        }

        void PanelSelectedFurniture(float w)
        {
            var f = SelFurniture;
            if (f == null) return;
            var def = FurnitureCatalog.Get(f.type);
            var sz = FurnitureCatalog.SizeOf(def, f);
            if (def != null) GUILayout.Label($"幅 {sz.x:0.00} × 奥行 {sz.z:0.00} × 高さ {sz.y:0.00} m", Ui.small);
            if (def != null && def.resizable)
            {
                float sw = sz.x, sd = sz.z, sh = sz.y;
                if (Ui.Stepper("幅", ref sw, 0.05f, 0.3f, 6f)) { RecordUndo(); f.size = new Vector3(sw, sh, sd); Changed(); }
                if (Ui.Stepper("奥行", ref sd, 0.05f, 0.2f, 2f)) { RecordUndo(); f.size = new Vector3(sw, sh, sd); Changed(); }
                if (Ui.Stepper("高さ", ref sh, 0.05f, 0.3f, 2.4f)) { RecordUndo(); f.size = new Vector3(sw, sh, sd); Changed(); }
            }
            GUILayout.Label("選択中の家具はドラッグで移動できます", Ui.small);
            GUILayout.BeginHorizontal();
            if (Ui.Button("左 90°")) RotateFurniture(-90f);
            if (Ui.Button("左 15°")) RotateFurniture(-15f);
            if (Ui.Button("右 15°")) RotateFurniture(15f);
            if (Ui.Button("右 90°")) RotateFurniture(90f);
            GUILayout.EndHorizontal();
            GUILayout.Label("色", Ui.small);
            var c = Ui.Swatches(f.color, w);
            if (c.HasValue) { RecordUndo(); f.color = c.Value; Changed(); }
            Ui.Space(4);
            GUILayout.BeginHorizontal();
            if (Ui.Button("複製"))
            {
                RecordUndo();
                var copy = new FurnitureItem { id = project.NewId(), floor = f.floor, type = f.type, pos = f.pos + new Vector2(0.3f, -0.3f), rotation = f.rotation, color = f.color };
                project.furniture.Add(copy);
                Changed();
                Select(Sel.Furniture, copy.id);
            }
            if (Ui.Button("削除")) DeleteSelection();
            GUILayout.EndHorizontal();
        }

        void PanelBackground(float w)
        {
            var bg = project.background;
            GUILayout.Label("間取り図の画像 (PNG / JPEG) を読み込んで、その上をなぞって壁を描きます。", Ui.label);
            if (FileButton(bg.hasImage ? "別の画像を読み込む" : "画像を読み込む"))
                files.PickFile("image/*", OnBackgroundPicked);
            if (!bg.hasImage) return;

            Ui.Space();
            bool vis = GUILayout.Toggle(bg.visible, " 下絵を表示", Ui.label);
            if (vis != bg.visible) { bg.visible = vis; Changed(); }
            GUILayout.BeginHorizontal();
            GUILayout.Label("濃さ", Ui.small, GUILayout.Width(52));
            float op = GUILayout.HorizontalSlider(bg.opacity, 0.1f, 1f);
            GUILayout.EndHorizontal();
            if (Mathf.Abs(op - bg.opacity) > 0.005f) { bg.opacity = op; builder.UpdateBackground(bg); dirty = true; dirtyTime = Time.unscaledTime; }

            Ui.Space();
            GUILayout.Label("縮尺合わせ", Ui.title);
            GUILayout.Label($"現在の画像の幅: {bg.width:0.00} m", Ui.small);
            if (calibStep == 0)
            {
                GUILayout.Label("図面の中で長さがわかる線 (例: 外壁 9.1m) の両端をタップして、実際の長さを入力します。", Ui.small);
                if (Ui.Button("2 点を指定して縮尺を合わせる")) { calibStep = 1; bgMoveMode = false; Toast("1 点目をタップ"); }
            }
            else if (calibStep < 3)
            {
                GUILayout.Label(calibStep == 1 ? "▶ 1 点目をタップしてください" : "▶ 2 点目をタップしてください", Ui.label);
                if (Ui.Button("やめる")) calibStep = 0;
            }
            else
            {
                GUILayout.Label("2 点間の実際の長さ", Ui.small);
                Ui.Stepper("1 m", ref calibLength, 1f, 0.1f, 200f);
                Ui.Stepper("10 cm", ref calibLength, 0.1f, 0.1f, 200f);
                Ui.Stepper("1 cm", ref calibLength, 0.01f, 0.1f, 200f);
                GUILayout.BeginHorizontal();
                if (Ui.Button("適用", true)) ApplyCalibration();
                if (Ui.Button("やめる")) calibStep = 0;
                GUILayout.EndHorizontal();
            }

            Ui.Space();
            bool mv = GUILayout.Toggle(bgMoveMode, " ドラッグで下絵を移動する", Ui.label);
            if (mv != bgMoveMode) { bgMoveMode = mv; if (mv) calibStep = 0; }
            Ui.Space();
            if (Ui.Button("下絵を削除"))
            {
                RecordUndo();
                bg.hasImage = false;
                bgBytes = null;
                bgImageChanged = true;
                builder.SetBackgroundTexture(null);
                Changed();
            }
        }

        void PanelWall(float w)
        {
            GUILayout.Label(chainActive
                ? "続けてタップすると壁がつながります。最初の点をタップすると閉じます。"
                : "タップした点から点へ壁を描きます。既存の端点はドラッグで動かせます。", Ui.label);
            if (chainActive && Ui.Button("ここで描き終える", true)) EndChain();
            Ui.Space();
            Ui.Stepper("壁の厚さ", ref newWallThickness, 0.01f, 0.05f, 0.5f);
            Ui.Stepper("壁の高さ", ref newWallHeight, 0.05f, 0.3f, 6f);
            GUILayout.Label("グリッド (吸着の間隔)", Ui.small);
            string[] grids = { "1cm", "5cm", "10cm", "45.5cm" };
            float[] gv = { 0.01f, 0.05f, 0.1f, 0.455f };
            int gi = ChipGrid(grids, Array.IndexOf(gv, grid), w, 60f);
            if (gi >= 0) grid = gv[gi];
            orthoAssist = GUILayout.Toggle(orthoAssist, " 水平・垂直に補正する", Ui.label);
            Ui.Space();
            GUILayout.Label("壁を選んで消すときは「見る」で壁をタップしてください。", Ui.small);
        }

        void PanelRoom(float w)
        {
            GUILayout.Label("部屋の角を順にタップします。最初の点をタップするか「確定」で床ができます。", Ui.label);
            GUILayout.BeginHorizontal();
            if (Ui.Button($"確定 ({roomPts.Count}点)", roomPts.Count >= 3)) FinishRoom();
            if (Ui.Button("1 点戻す") && roomPts.Count > 0) roomPts.RemoveAt(roomPts.Count - 1);
            GUILayout.EndHorizontal();
            if (Ui.Button("壁の外周に合わせて床を作る")) AutoFloorFromWalls();
            Ui.Space();
            GUILayout.Label("新しい部屋の名前", Ui.small);
            int ni = ChipGrid(RoomNames, Array.IndexOf(RoomNames, newRoomName), w, 70f);
            if (ni >= 0) newRoomName = RoomNames[ni];
            GUILayout.Label("床材", Ui.small);
            var pats = MaterialLibrary.FloorPatterns;
            int pi = ChipGrid(PatternLabels(pats), Array.IndexOf(pats, newRoomPattern), w);
            if (pi >= 0) newRoomPattern = pats[pi];
        }

        void PanelOpening(float w)
        {
            GUILayout.Label("種類を選んでから、壁をタップすると付けられます。付けた後は「見る」でタップして大きさを変えられます。", Ui.label);
            string[] types = { "ドア", "引き戸", "腰窓", "掃き出し窓", "折れ戸" };
            int ti = ChipGrid(types, (int)newOpType, w, 70f);
            if (ti >= 0)
            {
                newOpType = (OpeningType)ti;
                OpeningDefaults(newOpType, out newOpWidth, out _, out _);
            }
            Ui.Stepper("幅", ref newOpWidth, 0.05f, 0.3f, 5f);
        }

        void PanelFurniture(float w)
        {
            if (SelFurniture != null)
            {
                GUILayout.Label(FurnitureCatalog.Get(SelFurniture.type)?.name ?? "家具", Ui.title);
                PanelSelectedFurniture(w);
                if (Ui.Button("選択を解除して家具を追加")) Select(Sel.None, 0);
                return;
            }
            GUILayout.Label("追加したい家具を選んでください。画面の中央に置かれます。", Ui.small);
            int ci = ChipGrid(FurnitureCatalog.Categories, furnCategory, w, 96f);
            if (ci >= 0) furnCategory = ci;
            Ui.Space(4);
            var items = new List<FurnitureDef>();
            foreach (var d in FurnitureCatalog.All) if (d.category == FurnitureCatalog.Categories[furnCategory]) items.Add(d);
            var labels = new List<string>();
            foreach (var d in items) labels.Add(d.name);
            int ii = ChipGrid(labels, -1, w, 140f);
            if (ii >= 0) AddFurniture(items[ii]);
        }

        void PanelFile(float w)
        {
            GUILayout.Label("変更は自動でこの端末 (ブラウザ) に保存されます。別の端末に移すときは「ファイルに書き出す」を使ってください。", Ui.small);
            Ui.Space(4);
            if (Ui.Button("今すぐ保存")) { SaveNow(); Toast("保存しました"); }
            if (Ui.Button("ファイルに書き出す (.json)"))
            {
                var pf = new ProjectFile { project = project, backgroundImageBase64 = bgBytes != null && project.background.hasImage ? Convert.ToBase64String(bgBytes) : null };
                string msg = files.SaveText("homemake_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".json", JsonUtility.ToJson(pf));
                if (msg != null) Toast(msg);
            }
            if (FileButton("ファイルから読み込む"))
                files.PickFile(".json,application/json", OnProjectFilePicked);
            if (HasBundledHouse && Ui.Button("わが家のデータを開き直す") && TryLoadBundledHouse(out var bundled))
            {
                RecordUndo();
                project = bundled;
                bgBytes = null;
                bgImageChanged = true;
                builder.SetBackgroundTexture(null);
                selKind = Sel.None;
                Changed();
                FrameAll();
                Toast("家のデータを開き直しました");
            }
            Ui.Space();
            if (Ui.Button("サンプルの家を開く"))
            {
                RecordUndo();
                project = SampleHouse.Create();
                bgBytes = null;
                bgImageChanged = true;
                builder.SetBackgroundTexture(null);
                selKind = Sel.None;
                Changed();
                FrameAll();
            }
            if (!confirmNew)
            {
                if (Ui.Button("新しく作る (すべて消去)")) confirmNew = true;
            }
            else
            {
                GUILayout.Label("本当にすべて消去しますか? (「戻す」で取り消せます)", Ui.label);
                GUILayout.BeginHorizontal();
                if (Ui.Button("消去する", true))
                {
                    RecordUndo();
                    project = new HomeProject();
                    bgBytes = null;
                    bgImageChanged = true;
                    builder.SetBackgroundTexture(null);
                    selKind = Sel.None;
                    confirmNew = false;
                    Changed();
                    SetTool(Tool.Background);
                    Toast("下絵の画像を読み込むか、「壁」で描き始めましょう", 4f);
                }
                if (Ui.Button("やめる")) confirmNew = false;
                GUILayout.EndHorizontal();
            }
        }

        void OnProjectFilePicked(byte[] bytes, string name)
        {
            try
            {
                string json = System.Text.Encoding.UTF8.GetString(bytes);
                var pf = JsonUtility.FromJson<ProjectFile>(json);
                if (pf == null || pf.project == null || pf.app != "HomeMake") { Toast("HomeMake のファイルではありません"); return; }
                RecordUndo();
                project = pf.project;
                bgBytes = string.IsNullOrEmpty(pf.backgroundImageBase64) ? null : Convert.FromBase64String(pf.backgroundImageBase64);
                bgImageChanged = true;
                LoadBackgroundTexture(bgBytes);
                selKind = Sel.None;
                Changed();
                FrameAll();
                Toast("読み込みました: " + name);
            }
            catch (Exception e)
            {
                Toast("読み込めませんでした: " + e.Message, 4f);
            }
        }

        /// <summary>
        /// ファイル選択を開くボタン。ブラウザではボタンを押した瞬間に予約する必要がある
        /// (指を離したときに JavaScript 側でダイアログを開く)。
        /// </summary>
        bool FileButton(string text)
        {
            if (!FileBridge.IsWebGL) return Ui.Button(text);
            var rect = GUILayoutUtility.GetRect(new GUIContent(text), Ui.button);
            bool pressed = Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition);
            GUI.Button(rect, text, Ui.button);
            return pressed;
        }
    }
}
