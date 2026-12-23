// Ввод текста в браузере телефона: окно ввода рисует страница (tools/web/login.html, window.admText), сюда приходит результат
mergeInto(LibraryManager.library, {
  AdmTextAvailable: function () { return window.admText && window.admText.touch ? 1 : 0; },
  AdmTextOpen: function (text, multi) { window.admText.open(UTF8ToString(text), !!multi); },
  AdmTextState: function () { return window.admText ? window.admText.state : 2; },
  AdmTextValue: function () {
    var s = window.admText ? window.admText.value : "", n = lengthBytesUTF8(s) + 1, p = _malloc(n);
    stringToUTF8(s, p, n); return p;
  }
});
