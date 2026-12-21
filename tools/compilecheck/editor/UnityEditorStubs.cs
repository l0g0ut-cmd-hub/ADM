// Заглушки UnityEditor, нужные только на уровне объявлений (атрибуты, using). Без них компилятор видит ошибки
// объявлений и вообще не проверяет тела методов — а ошибки вроде дублей имён сидят именно там.
namespace UnityEditor
{
    [System.AttributeUsage(System.AttributeTargets.Method)]
    public class MenuItemAttribute : System.Attribute
    {
        public MenuItemAttribute(string itemName) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction, int priority) { }
        public int priority;
    }
    public class InitializeOnLoadAttribute : System.Attribute { }
    public class InitializeOnLoadMethodAttribute : System.Attribute { }
}
namespace UnityEditor.Build { internal static class CompileCheckStub { } }
namespace UnityEditor.Build.Reporting { internal static class CompileCheckStub { } }
namespace UnityEditor.SceneManagement { internal static class CompileCheckStub { } }
