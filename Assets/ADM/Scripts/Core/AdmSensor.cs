using UnityEngine;

namespace Adm
{
    public enum SensorWatch
    {
        /// <summary>1, когда узел watchId закрыт (задвинут).</summary>
        Closed,
        /// <summary>1, когда узел watchId установлен.</summary>
        Installed,
        /// <summary>1, когда узел watchId заперт.</summary>
        Locked,
        /// <summary>1, когда узел watchId в состоянии «не Ok» (замят, повреждён) — например, банкнота на END PLATE.</summary>
        Faulty,
        /// <summary>1, когда узел watchId открыт (выдвинут).</summary>
        Opened
    }

    /// <summary>
    /// Датчик (концевик, фотодатчик) — бит маски главной платы. Сидит на том же объекте, что и AdmComponent датчика.
    /// Сигнал доходит до платы через линию line (разъём и контакты). Неисправности: сам датчик (Damaged),
    /// кронштейн (Misaligned) — тогда бит залипает в stuck-значении; линия — см. AdmMachine.
    /// </summary>
    [RequireComponent(typeof(AdmComponent))]
    public class AdmSensor : MonoBehaviour
    {
        [Tooltip("Номер бита в маске (docs/kb/sensors.json)")]
        public int bit;
        public string watchId;
        public SensorWatch watch;
        [Tooltip("Инвертировать физический сигнал (н.з. концевик шторки мешка: 0 — норма)")]
        public bool invert;
        [Tooltip("Линия до платы: XP1.1-2, XP4.3-4, XP20…")]
        public string line;

        public bool Stuck { get; private set; }
        public int StuckValue { get; private set; }

        public void SetStuck(int value) { Stuck = true; StuckValue = value; }
        public void ClearFault() { Stuck = false; }

        /// <summary>Физическое состояние наблюдаемого узла (без учёта неисправностей датчика).</summary>
        public bool Physical(AdmMachine m)
        {
            // watchId может перечислять несколько узлов через запятую (сигнал = ИЛИ)
            foreach (var id in watchId.Split(','))
                if (PhysicalOne(m, id.Trim())) return true;
            return false;
        }

        bool PhysicalOne(AdmMachine m, string id)
        {
            var c = m.Get(id);
            if (c == null) return false;
            switch (watch)
            {
                case SensorWatch.Closed: return !c.IsOpen;
                case SensorWatch.Installed: return c.Installed;
                case SensorWatch.Locked: return c.IsLocked;
                case SensorWatch.Faulty: return c.Condition == ComponentCondition.Jammed;
                case SensorWatch.Opened: return c.IsOpen;
            }
            return false;
        }

        /// <summary>Значение бита, которое видит плата.</summary>
        public int Read(AdmMachine m)
        {
            int v;
            if (Stuck) v = StuckValue;
            else v = (Physical(m) ^ invert) ? 1 : 0;
            if (!m.LineOk(line)) v = invert ? 1 : 0; // обрыв: контакт разомкнут
            return v;
        }

        /// <summary>Замер концевика мультиметром: замыкает ли при нажатии.</summary>
        public bool ClosesWhenPressed(AdmComponent self) => self.Condition != ComponentCondition.Damaged;
    }
}
