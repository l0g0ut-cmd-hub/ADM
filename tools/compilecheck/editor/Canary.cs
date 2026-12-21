// Контрольная ошибка: filter_editor.py ждёт её в выводе. Если её нет — тела методов не проверялись
// (появилась новая ошибка объявлений из-за UnityEditor), и проверка считается проваленной.
namespace CompileCheckCanary
{
    static class Canary
    {
        static int M() { int x = 1; { int x = 2; return x; } }
    }
}
