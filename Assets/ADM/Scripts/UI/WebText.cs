#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Поля ввода IMGUI, которые работают и в браузере телефона. Там Unity не открывает экранную клавиатуру для GUI.TextField, поэтому
    /// нажатие на поле открывает окно ввода самой страницы, а текст возвращается сюда. Везде, кроме браузера с сенсорным экраном, это обычные поля.
    /// </summary>
    public static class WebText
    {
        public static string Field(Rect r, string v, GUIStyle st, string id, bool multi = false, bool locked = false)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Touch) return Web(GUI.Button(r, v, st) && !locked, v, id, multi);
#endif
            return multi ? GUI.TextArea(r, v, st) : GUI.TextField(r, v, st);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int AdmTextAvailable();
        [DllImport("__Internal")] static extern void AdmTextOpen(string text, int multi);
        [DllImport("__Internal")] static extern int AdmTextState();   // 0 — вводят, 1 — готово, 2 — отмена
        [DllImport("__Internal")] static extern string AdmTextValue();
        static int _touch = -1; static string _id;
        static bool Touch { get { if (_touch < 0) _touch = AdmTextAvailable(); return _touch == 1; } }

        static string Web(bool click, string v, string id, bool multi)
        {
            if (_id == id)
            {
                int s = AdmTextState();
                if (s != 0) { _id = null; WebGLInput.captureAllKeyboardInput = true; GUI.changed = true; if (s == 1) return AdmTextValue(); }
            }
            else if (click && _id == null) { _id = id; WebGLInput.captureAllKeyboardInput = false; AdmTextOpen(v ?? "", multi ? 1 : 0); }
            return v;
        }
#endif
    }
}
