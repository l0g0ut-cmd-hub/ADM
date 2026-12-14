using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Описание реального узла АДМ. Заполняется по сервисной документации.</summary>
    [CreateAssetMenu(menuName = "ADM/Component Definition", fileName = "CMP_")]
    public class ComponentDefinition : ScriptableObject
    {
        [Tooltip("Уникальный id (латиница), на него ссылаются неисправности и процедуры")]
        public string id;
        public string displayName;
        public string partNumber;
        public AdmZone zone;
        [TextArea] public string description;

        [Header("Обслуживание")]
        public bool removable;
        public bool openable;
        public bool lockable;
        public bool cleanable;
        [Tooltip("Чем крепится, какой инструмент нужен")]
        public string fasteners;
        public string requiredTool;
        [Tooltip("Нельзя снимать или подключать под напряжением")]
        public bool requiresPowerOff;

        [Tooltip("id узлов (дверей/крышек), которые должны быть открыты, чтобы получить доступ")]
        public List<string> requiresOpen = new List<string>();
        [Tooltip("id узлов, которые должны быть сняты, чтобы получить доступ")]
        public List<string> requiresRemoved = new List<string>();
        public List<string> connectors = new List<string>();

        [Header("Источник")]
        [Tooltip("Документ и страница, откуда взяты данные")]
        public string sourceRef;
    }
}
