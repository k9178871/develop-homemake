using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    /// <summary>動作確認用のサンプル (2LDK・約 9.1m x 7.3m)。</summary>
    public static class SampleHouse
    {
        public static HomeProject Create()
        {
            var p = new HomeProject();
            Color wallWhite = MaterialLibrary.Palette[1];

            Wall W(float ax, float az, float bx, float bz, float thick = 0.15f)
            {
                var w = new Wall { id = p.NewId(), a = new Vector2(ax, az), b = new Vector2(bx, bz), thickness = thick, color = wallWhite, pattern = (int)SurfacePattern.Fabric };
                p.walls.Add(w);
                return w;
            }
            Opening Door(float offset, float width = 0.8f) => new Opening { type = (int)OpeningType.Door, offset = offset, width = width, height = 2.0f };
            Opening Sliding(float offset, float width = 1.6f) => new Opening { type = (int)OpeningType.SlidingDoor, offset = offset, width = width, height = 2.0f };
            Opening Win(float offset, float width, float sill = 0.9f, float height = 1.1f) => new Opening { type = (int)OpeningType.Window, offset = offset, width = width, sill = sill, height = height };
            Opening Tall(float offset, float width) => new Opening { type = (int)OpeningType.TallWindow, offset = offset, width = width, sill = 0.05f, height = 2.0f };

            // 外壁
            var south = W(0, 0, 9.1f, 0);
            south.openings.Add(Win(1.3f, 0.6f, 1.2f, 0.6f));  // 浴室の小窓
            south.openings.Add(Door(4.1f, 0.9f));              // 玄関
            south.openings.Add(Win(7.28f, 1.6f));
            var east = W(9.1f, 0, 9.1f, 7.28f);
            east.openings.Add(Win(1.82f, 1.2f));
            east.openings.Add(Win(5.46f, 1.2f));
            var north = W(9.1f, 7.28f, 0, 7.28f);
            north.openings.Add(Win(1.82f, 1.6f));
            north.openings.Add(Tall(6.4f, 2.4f));              // リビングの掃き出し窓
            var west = W(0, 7.28f, 0, 0);
            west.openings.Add(Win(3.0f, 1.6f));

            // 間仕切り
            var mid = W(5.46f, 0, 5.46f, 7.28f, 0.1f);
            mid.openings.Add(Door(1.0f));
            mid.openings.Add(Door(6.3f));
            W(5.46f, 3.64f, 9.1f, 3.64f, 0.1f);
            W(0, 1.82f, 2.73f, 1.82f, 0.1f);
            var bathWall = W(2.73f, 1.82f, 2.73f, 0, 0.1f);
            bathWall.openings.Add(Sliding(0.9f, 0.8f));

            // 床
            Room R(string name, SurfacePattern pat, Color c, params float[] xz)
            {
                var r = new Room { id = p.NewId(), name = name, pattern = (int)pat, color = c, points = new List<Vector2>() };
                for (int i = 0; i + 1 < xz.Length; i += 2) r.points.Add(new Vector2(xz[i], xz[i + 1]));
                p.rooms.Add(r);
                return r;
            }
            R("LDK", SurfacePattern.Wood, MaterialLibrary.Palette[5], 0, 1.82f, 2.73f, 1.82f, 2.73f, 0, 5.46f, 0, 5.46f, 7.28f, 0, 7.28f);
            R("浴室・洗面", SurfacePattern.Tile, MaterialLibrary.Palette[0], 0, 0, 2.73f, 0, 2.73f, 1.82f, 0, 1.82f);
            R("洋室1", SurfacePattern.Wood, MaterialLibrary.Palette[6], 5.46f, 3.64f, 9.1f, 3.64f, 9.1f, 7.28f, 5.46f, 7.28f);
            R("和室", SurfacePattern.Tatami, new Color(0.85f, 0.85f, 0.62f), 5.46f, 0, 9.1f, 0, 9.1f, 3.64f, 5.46f, 3.64f);

            // 家具
            void F(string type, float x, float z, float rot = 0f, Color? c = null)
            {
                var def = FurnitureCatalog.Get(type);
                if (def == null) return;
                p.furniture.Add(new FurnitureItem { id = p.NewId(), type = type, pos = new Vector2(x, z), rotation = rot, color = c ?? def.defaultColor });
            }
            F("sofa3", 2.0f, 6.65f, 180f);
            F("rug", 2.0f, 5.6f);
            F("lowtable", 2.0f, 5.6f);
            F("tvboard", 2.0f, 4.35f, 0f);
            F("plant", 0.4f, 6.85f);
            F("kitchen", 4.0f, 2.4f, 180f);
            F("fridge", 5.0f, 0.5f, 0f);
            F("dining", 4.0f, 4.0f);
            F("chair", 3.6f, 3.45f, 0f);
            F("chair", 4.4f, 3.45f, 0f);
            F("chair", 3.6f, 4.55f, 180f);
            F("chair", 4.4f, 4.55f, 180f);
            F("bathtub", 0.9f, 0.5f, 90f);
            F("washbasin", 2.3f, 1.45f, 180f);
            F("bed_double", 7.9f, 5.5f, 270f);
            F("desk", 6.3f, 6.85f, 180f);
            F("chair", 6.3f, 6.35f, 0f);
            F("wardrobe", 8.5f, 3.98f, 0f);
            F("futon", 7.3f, 1.8f, 90f, MaterialLibrary.Palette[10]);
            F("chest", 8.8f, 1.8f, 270f);
            return p;
        }
    }
}
