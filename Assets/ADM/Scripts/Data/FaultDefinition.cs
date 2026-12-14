using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    public enum EffectKind
    {
        /// <summary>Узел target в состоянии condition.</summary>
        Condition,
        /// <summary>Концевик target залип: читается как stuckValue, лечится заменой или регулировкой.</summary>
        SensorStuck,
        /// <summary>Линия target (XP4, XP4.3-4, J1…) в состоянии line.</summary>
        Line,
        /// <summary>Переопределение показаний прошивки/замеров: key = value.</summary>
        Override
    }

    [Serializable]
    public class CauseEffect
    {
        public EffectKind kind;
        public string target;
        public ComponentCondition condition;
        public int stuckValue;
        public LineState line;
        public string key;
        public string value;
    }

    /// <summary>Скрытая причина неисправности. Симптом общий, ремонт — свой.</summary>
    [Serializable]
    public class FaultCause
    {
        public string id;
        public string title;
        public List<CauseEffect> effects = new List<CauseEffect>();
        [Tooltip("Как устраняется (подсказка в режиме обучения)")]
        public List<string> fixSteps = new List<string>();
        public List<string> parts = new List<string>();
    }

    /// <summary>Типовая неисправность АДМ (импорт из docs/kb/faults.json: меню ADM → Import Knowledge Base).</summary>
    [CreateAssetMenu(menuName = "ADM/Fault Definition", fileName = "FLT_")]
    public class FaultDefinition : ScriptableObject
    {
        public string id;
        public string title;
        public string group;
        [Tooltip("Сообщения на экране АДМ из инструкции (для справки; экран формирует прошивка)")]
        public List<string> screen = new List<string>();
        [Tooltip("Блокировка, которую выставляет неисправность (0 — нет)")]
        public int blockCode;
        public bool collectorRequired;
        public List<string> diagnoseSteps = new List<string>();
        public List<string> afterSteps = new List<string>();
        public List<string> tools = new List<string>();
        public List<string> docs = new List<string>();
        public List<FaultCause> causes = new List<FaultCause>();
    }
}
