using UnityEngine;

namespace Adm
{
    /// <summary>Метка ноутбука на столе: тап по нему открывает MAI.</summary>
    public class LaptopTarget : MonoBehaviour
    {
        // смотанный USB-кабель лежит на столе справа от ноутбука с самого начала
        void Start() => MaiCables.Ensure();
    }
}
