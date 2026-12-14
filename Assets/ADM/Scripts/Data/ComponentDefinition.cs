using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Описание реального узла АДМ (данные — docs/kb/components.json и machine.md).</summary>
    [CreateAssetMenu(menuName = "ADM/Component Definition", fileName = "CMP_")]
    public class ComponentDefinition : ScriptableObject
    {
        [Tooltip("Уникальный id (латиница), на него ссылаются неисправности в docs/kb/faults.json")]
        public string id;
        public string displayName;
        [Tooltip("Артикул ЗИП T-xxxxx")]
        public string partNumber;
        public AdmZone zone;
        [TextArea] public string description;

        [Header("Обслуживание")]
        public bool removable;
        public bool openable;
        public bool lockable;
        public bool cleanable;
        public bool adjustable;
        [Tooltip("Можно заменить на исправный из ЗИП")]
        public bool replaceable;
        public bool measurable;
        [Tooltip("Работы только при выключенной АДМ")]
        public bool requiresPowerOff;
        [Tooltip("Работы только при ВКЛЮЧЁННОЙ АДМ (батарейка CR2032)")]
        public bool requiresPowerOn;
        [Tooltip("Доступ только при открытом сейфе в присутствии инкассатора")]
        public bool requiresCollector;

        [Tooltip("id узлов, которые должны быть открыты (ящики, двери)")]
        public List<string> requiresOpen = new List<string>();
        [Tooltip("id узлов, которые должны быть сняты")]
        public List<string> requiresRemoved = new List<string>();

        public string sourceRef;
    }
}
