// ブラウザ (WebGL) 用のファイル読み込み・書き出し
mergeInto(LibraryManager.library, {

  // ブラウザはユーザー操作の中でしかファイル選択を開けないため、
  // Unity 側でボタンが押された時点で予約し、指 (マウス) を離した瞬間に開く。
  HM_RequestFilePicker: function (goNamePtr, methodPtr, acceptPtr) {
    var goName = UTF8ToString(goNamePtr);
    var method = UTF8ToString(methodPtr);
    var accept = UTF8ToString(acceptPtr);

    var input = document.getElementById('hm-file-input');
    if (!input) {
      input = document.createElement('input');
      input.type = 'file';
      input.id = 'hm-file-input';
      input.style.display = 'none';
      document.body.appendChild(input);
    }
    input.accept = accept;
    input.value = '';
    input.onchange = function (e) {
      var file = e.target.files && e.target.files[0];
      if (!file) return;
      var reader = new FileReader();
      reader.onload = function () {
        var result = reader.result;
        var b64 = result.substring(result.indexOf(',') + 1);
        SendMessage(goName, method, file.name.replace(/\|/g, '_') + '|' + b64);
      };
      reader.readAsDataURL(file);
    };

    var open = function () {
      document.removeEventListener('pointerup', open, true);
      document.removeEventListener('touchend', open, true);
      document.removeEventListener('mouseup', open, true);
      input.click();
    };
    document.addEventListener('pointerup', open, true);
    document.addEventListener('touchend', open, true);
    document.addEventListener('mouseup', open, true);
  },

  HM_DownloadText: function (fileNamePtr, textPtr) {
    var name = UTF8ToString(fileNamePtr);
    var text = UTF8ToString(textPtr);
    var blob = new Blob([text], { type: 'application/json' });
    var url = URL.createObjectURL(blob);
    var a = document.createElement('a');
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    setTimeout(function () { document.body.removeChild(a); URL.revokeObjectURL(url); }, 1000);
  },

  // persistentDataPath (IndexedDB) への書き込みを確定させる
  HM_SyncFS: function () {
    if (typeof FS !== 'undefined' && FS.syncfs) {
      FS.syncfs(false, function (err) { if (err) console.warn('HomeMake syncfs:', err); });
    }
  }
});
