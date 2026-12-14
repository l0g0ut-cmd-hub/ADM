using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Сцена АДМ MONIRON 6 версии 5 (плата ADM MAIN 1.4) в пустом помещении.
    /// Габариты — PNR/PNR_mestov5.pdf (500×680×587, сейф 485×≈545×450, сервисная зона выдвигается на 420 мм),
    /// компоновка — docs/kb/machine.md и фото заказчика в docs/kb/reference. Геометрия блочная (этап 1):
    /// размеры и положение узлов верные, формы упрощены; детальные модели заменят блоки по одному.
    /// Оси: X вправо, Y вверх, фронт машины смотрит в −Z. 1 unit = 1 м.
    /// </summary>
    public static class AdmV5Builder
    {
        public const string ScenePath = "Assets/ADM/Scenes/Main.unity";
        const string DefDir = "Assets/ADM/Data/Components";
        const string MatDir = "Assets/ADM/Materials";

        // ---- габариты (м)
        const float SafeW = 0.485f, SafeH = 0.545f, SafeD = 0.45f, Wall = 0.03f;
        const float HeadW = 0.50f, HeadH = 0.135f, HeadFront = -0.361f; // голова выступает вперёд на 136 мм
        const float SafeFront = -SafeD / 2f, SafeBack = SafeD / 2f;
        const float DoorT = 0.06f;
        const float SvcW = 0.232f, ValW = 0.255f;

        static Shader _shader;
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, ComponentDefinition> Defs = new Dictionary<string, ComponentDefinition>();
        static Transform _root;

        public static IEnumerable<string> ComponentIds()
        {
            var ids = new List<string>();
            foreach (var d in Spec()) ids.Add(d.id);
            return ids;
        }

        [MenuItem("ADM/Build ADM v5 Scene", priority = 10)]
        public static void BuildMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var sb = new StringBuilder();
            Build(sb);
            Debug.Log(sb.ToString());
        }

        public static void Build(StringBuilder report)
        {
            Mats.Clear(); Defs.Clear();
            EnsureFolder(DefDir); EnsureFolder(MatDir); EnsureFolder("Assets/ADM/Scenes");

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _shader = temp.GetComponent<Renderer>().sharedMaterial.shader;
            UnityEngine.Object.DestroyImmediate(temp);

            foreach (var d in Spec()) SaveDef(d);
            var faults = KbImporter.Import(new HashSet<string>(ComponentIds()), report);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.57f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.40f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.22f);
            BuildRoom();
            var adm = BuildMachine();
            // Ассеты перечитываются из базы: ссылки, созданные до NewScene, могли выгрузиться
            var fmc = adm.GetComponent<FaultManager>();
            foreach (var guid in AssetDatabase.FindAssets("t:FaultDefinition", new[] { KbImporter.OutDir }))
            {
                var fd = AssetDatabase.LoadAssetAtPath<FaultDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (fd != null) fmc.catalog.Add(fd);
            }
            fmc.catalog.Sort((a, b) => faults.FindIndex(x => x != null && x.id == a.id).CompareTo(faults.FindIndex(x => x != null && x.id == b.id)));
            BuildCameraAndUi(adm);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            report.Append($"PROBE|scene|АДМ v5: узлов {Defs.Count}, неисправностей в каталоге {fmc.catalog.Count}\n");
        }

        // ================================================================ описание узлов

        class D
        {
            public string id, name, pn, desc;
            public AdmZone zone;
            public bool rem, open, lck, clean, adj, repl, meas, pOff, pOn, coll;
            public string[] reqOpen = new string[0], reqRem = new string[0];
        }

        static D N(string id, string name, string pn, AdmZone z) => new D { id = id, name = name, pn = pn, zone = z };

        static List<D> Spec()
        {
            const string SD = "service_drawer", VD = "validator_drawer", DOOR = "safe_door";
            return new List<D>
            {
                // Голова: выдвижные зоны
                new D { id = SD, name = "Сервисная зона (левый ящик)", pn = "T-06952", zone = AdmZone.ServiceDrawer, open = true, lck = true,
                        desc = "Ключ Euro Locks 0906 (T-06814). Открывать после авторизации картой сервиса, иначе блокировка 6" },
                new D { id = VD, name = "Зона валидатора (правый ящик)", pn = "T-07028", zone = AdmZone.ValidatorDrawer, open = true,
                        desc = "Рельсы 2×350 мм, ограничитель выдвижения T-07369" },
                new D { id = "top_cover", name = "Верхняя крышка АДМ", zone = AdmZone.Head, rem = true, desc = "2 винта. Под ней датчик положения валидатора и скоба аварийного извлечения мешка" },
                N("sens_service_zone", "Защёлка PS-901 и датчик сервисной зоны", "T-06572", AdmZone.Head),
                N("sens_validator_pos", "Датчик положения валидатора (концевик KDN-1)", "T-06174", AdmZone.Head),

                // Сервисная зона
                new D { id = "ups", name = "ИБП EA200-450VA ver.2", pn = "T-07264", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOff = true, reqOpen = new[] { SD },
                        desc = "Кнопка включения АДМ. Светодиоды: жёлтый — выход, зелёный — сеть, красный — от батареи" },
                new D { id = "psu", name = "Блок питания T-120D", pn = "T-06175", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOff = true, reqOpen = new[] { SD } },
                new D { id = "mainboard", name = "Главная плата ADM MAIN 1.4 (GD32F450)", pn = "T-06863", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOff = true, reqOpen = new[] { SD },
                        desc = "Кнопки SW2 «+», SW3 «–», SW4 «SET». Светодиод D2 — работа" },
                new D { id = "cr2032", name = "Батарейка CR2032 (XP8)", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOn = true, reqOpen = new[] { SD },
                        desc = "Менять ТОЛЬКО на включённой плате" },
                new D { id = "main_cable", name = "Кабельная сборка сервисной зоны DF-PI-23", pn = "T-07187", zone = AdmZone.ServiceDrawer, repl = true, pOff = true, reqOpen = new[] { SD } },
                new D { id = "ups_cable", name = "Кабельная сборка ИБП (J1)", pn = "T-07209", zone = AdmZone.ServiceDrawer, repl = true, pOff = true, reqOpen = new[] { SD } },
                new D { id = "df_pi_06", name = "Кабель питания MagicBox DF-PI-06V3 (XP11)", pn = "T-06291", zone = AdmZone.ServiceDrawer, repl = true, pOff = true, reqOpen = new[] { SD } },

                // Зона валидатора
                new D { id = "validator", name = "Валидатор Moniron DS", pn = "T-06767", zone = AdmZone.ValidatorDrawer, rem = true, repl = true, clean = true, adj = true, pOff = true, reqOpen = new[] { VD },
                        desc = "Датчики ST1, ST2, UV, END, CIS. Переключатели: работа с АДМ 1-OFF 2-ON 3-OFF 4-ON" },
                new D { id = "validator_rear_cover", name = "Задняя крышка валидатора DS STOPPER 2", pn = "T-06698", zone = AdmZone.ValidatorDrawer, repl = true, reqOpen = new[] { VD }, reqRem = new[] { "validator" } },
                new D { id = "pedestal", name = "Пьедестал валидатора V3", pn = "T-07001", zone = AdmZone.ValidatorDrawer, rem = true, repl = true, adj = true, pOff = true, reqOpen = new[] { VD }, reqRem = new[] { "validator" },
                        desc = "Опломбирован (пломба на задний винт). Валидатор в пьедестале — на 2–3 мм дальше пьедестала" },
                new D { id = "carriage", name = "Каретка пьедестала V3", pn = "T-07002", zone = AdmZone.ValidatorDrawer, repl = true, clean = true, reqOpen = new[] { VD }, reqRem = new[] { "pedestal" } },
                new D { id = "end_plate", name = "Датчик каретки ADM END PLATE", pn = "T-06784", zone = AdmZone.ValidatorDrawer, repl = true, adj = true, meas = true, pOff = true, reqOpen = new[] { VD }, reqRem = new[] { "pedestal" },
                        desc = "LED + PHOTO + плата SENSE_END → XP20" },
                new D { id = "display_module", name = "Блок дисплея (ЖК, 4 кнопки, цифровая клавиатура)", pn = "T-06433", zone = AdmZone.ValidatorDrawer, repl = true, pOff = true, reqOpen = new[] { VD, SD } },

                // Сейф
                new D { id = DOOR, name = "Дверь сейфа", zone = AdmZone.Safe, open = true, lck = true, clean = true, coll = true,
                        desc = "Сейф Valberg, класс 1 по ГОСТ Р 50862. Ригели: 4 на кромке замка, 2 сверху" },
                N("safe_keypad", "Клавиатура замка PS 300 (E31)", "T-06573", AdmZone.Safe),
                new D { id = "krona", name = "Батарея «Крона» 9 В в замке", pn = "T-06280", zone = AdmZone.Safe, repl = true, meas = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "safe_lock", name = "Замок Promet PS310 с ригельной системой", pn = "T-06729", zone = AdmZone.Safe, repl = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "encryption_board", name = "Плата шифрования замка KEY LOCK2", pn = "T-07210", zone = AdmZone.Safe, repl = true, pOff = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "bag", name = "Денежный мешок с рамой", zone = AdmZone.Safe, rem = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "bag_shutter", name = "Затвор (шторка) мешка", zone = AdmZone.Safe, repl = true, coll = true, reqOpen = new[] { DOOR },
                        desc = "Заменить = аварийное извлечение мешка (Manual_Bag_jam)" },
                new D { id = "sens_safe_door", name = "Датчик двери сейфа (концевик KDN-1)", pn = "T-06174", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "bag" },
                        desc = "Вверху левой стенки сейфа, под кожухом на 4 винтах" },
                new D { id = "sens_bag", name = "Датчик мешка (концевик KDN-1)", pn = "T-06174", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "bag" },
                        desc = "На кронштейне (направляющей) мешка" },
                new D { id = "sens_lock", name = "Датчик замка", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "sens_bag_shutter", name = "Датчик шторки мешка (КВМ н.з.)", pn = "T-06568", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "bag" } },

                // Снаружи
                N("terminal", "Терминал Ingenico ICT220 и карты", "T-06037", AdmZone.Head),
                N("uzo", "УЗО ВД1-63 (тумблер питания АДМ)", "T-07177", AdmZone.Head),
            }.ConvertAll(Finish);
        }

        static D Finish(D d)
        {
            if (d.id.StartsWith("sens_") && d.id != "sens_service_zone" && d.id != "sens_validator_pos") return d;
            if (d.id == "sens_service_zone") { d.repl = d.adj = d.meas = true; d.reqOpen = new[] { "service_drawer" }; }
            if (d.id == "sens_validator_pos") { d.repl = d.adj = d.meas = true; d.reqOpen = new[] { "validator_drawer" }; d.reqRem = new[] { "top_cover" }; }
            return d;
        }

        static void SaveDef(D s)
        {
            var d = ScriptableObject.CreateInstance<ComponentDefinition>();
            d.id = s.id; d.displayName = s.name; d.partNumber = s.pn; d.zone = s.zone; d.description = s.desc;
            d.removable = s.rem; d.openable = s.open; d.lockable = s.lck; d.cleanable = s.clean; d.adjustable = s.adj;
            d.replaceable = s.repl; d.measurable = s.meas; d.requiresPowerOff = s.pOff; d.requiresPowerOn = s.pOn; d.requiresCollector = s.coll;
            d.requiresOpen.AddRange(s.reqOpen); d.requiresRemoved.AddRange(s.reqRem);
            d.sourceRef = "docs/kb/components.json, machine.md";
            var path = $"{DefDir}/CMP_{s.id}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(d, path);
            Defs[s.id] = d;
        }

        // ================================================================ помещение

        static void BuildRoom()
        {
            var room = new GameObject("Room").transform;
            Box(room, "Floor", new Vector3(0, -0.05f, 0), new Vector3(5, 0.1f, 5), "Tile", false);
            Box(room, "Wall_Back", new Vector3(0, 1.5f, 1.4f), new Vector3(5, 3, 0.1f), "Wall", false);
            Box(room, "Wall_Front", new Vector3(0, 1.5f, -2.5f), new Vector3(5, 3, 0.1f), "Wall", false);
            Box(room, "Wall_Left", new Vector3(-2.5f, 1.5f, 0), new Vector3(0.1f, 3, 5), "Wall", false);
            Box(room, "Wall_Right", new Vector3(2.5f, 1.5f, 0), new Vector3(0.1f, 3, 5), "Wall", false);

            var key = new GameObject("Key Light").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 0.9f; key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(50, -25, 0);
            var fill = new GameObject("Ceiling Light").AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 5; fill.intensity = 1.2f;
            fill.transform.position = new Vector3(-0.4f, 2.4f, -0.8f);
            var inner = new GameObject("Safe Inner Light").AddComponent<Light>();
            inner.type = LightType.Point; inner.range = 1.2f; inner.intensity = 0.5f;
            inner.transform.position = new Vector3(0.0f, 0.6f, -0.6f);
        }

        // ================================================================ машина

        static GameObject BuildMachine()
        {
            var adm = new GameObject("ADM6_v5");
            adm.transform.position = new Vector3(0, 0, 0.6f);
            _root = adm.transform;
            var machine = adm.AddComponent<AdmMachine>();
            var fm = adm.AddComponent<FaultManager>();
            machine.faults = fm; fm.machine = machine;
            var session = adm.AddComponent<TrainingSession>();
            session.machine = machine; session.faults = fm;

            BuildSafe();
            BuildHead();
            BuildTerminal();
            return adm;
        }

        static void BuildSafe()
        {
            var body = Group(_root, "SafeBody");
            float hw = SafeW / 2f;
            Box(body, "Left", new Vector3(-hw + Wall / 2, SafeH / 2, 0), new Vector3(Wall, SafeH, SafeD), "Steel");
            Box(body, "Right", new Vector3(hw - Wall / 2, SafeH / 2, 0), new Vector3(Wall, SafeH, SafeD), "Steel");
            Box(body, "Back", new Vector3(0, SafeH / 2, SafeBack - Wall / 2), new Vector3(SafeW, SafeH, Wall), "Steel");
            Box(body, "Bottom", new Vector3(0, 0.04f, 0), new Vector3(SafeW, 0.08f, SafeD), "Steel");
            Box(body, "Ceiling", new Vector3(0, SafeH - Wall / 2, 0), new Vector3(SafeW, Wall, SafeD), "Steel");
            // рамка проёма
            Box(body, "Frame_Top", new Vector3(0, SafeH - 0.02f, SafeFront + 0.01f), new Vector3(SafeW, 0.04f, 0.02f), "Steel");
            Box(body, "Frame_Bottom", new Vector3(0, 0.07f, SafeFront + 0.01f), new Vector3(SafeW, 0.06f, 0.02f), "Steel");
            // анкерные отверстия с заглушками
            foreach (var p in new[] { new Vector2(-0.13f, -0.1f), new Vector2(0.13f, -0.1f), new Vector2(-0.13f, 0.12f), new Vector2(0.13f, 0.12f) })
                Cyl(body, "AnchorPlug", new Vector3(p.x, 0.081f, p.y), new Vector3(0.035f, 0.003f, 0.035f), "Rubber");
            // направляющие мешка под потолком
            Box(body, "BagGuide_L", new Vector3(-0.07f, SafeH - 0.05f, 0.0f), new Vector3(0.02f, 0.05f, 0.34f), "Rail");
            Box(body, "BagGuide_R", new Vector3(0.19f, SafeH - 0.05f, 0.0f), new Vector3(0.02f, 0.05f, 0.34f), "Rail");
            // запасной мешок у левой стенки
            var spare = Group(body, "SpareBag");
            Box(spare, "Frame", new Vector3(-0.16f, 0.17f, -0.02f), new Vector3(0.06f, 0.18f, 0.20f), "PlasticDark");
            Box(spare, "Shutter", new Vector3(-0.13f, 0.17f, -0.02f), new Vector3(0.01f, 0.16f, 0.18f), "Green");
            Box(spare, "Cloth", new Vector3(-0.19f, 0.14f, 0.05f), new Vector3(0.05f, 0.12f, 0.15f), "Cloth");
            // гофра с кабелем двери
            Cyl(body, "DoorConduit", new Vector3(-0.2f, 0.42f, SafeFront + 0.06f), new Vector3(0.015f, 0.06f, 0.015f), "Rubber");
            // УЗО — в голове спереди справа у зоны валидатора (фото сверху); ввод питания — короб справа сзади
            var uzo = Node("uzo", _root, new Vector3(SafeW / 2f - 0.025f, SafeH + 0.065f, HeadFront + 0.10f));
            Box(uzo.transform, "UZO", Vector3.zero, new Vector3(0.036f, 0.085f, 0.07f), "Blue");
            Box(uzo.transform, "UZO_Lever", new Vector3(0, 0.01f, -0.037f), new Vector3(0.012f, 0.02f, 0.01f), "White");
            Box(_root, "PowerInletBox", new Vector3(SafeW / 2f + 0.02f, SafeH + 0.07f, SafeBack - 0.08f), new Vector3(0.04f, 0.11f, 0.10f), "Steel");

            // ---- датчики сейфа
            var sDoor = Node("sens_safe_door", _root, new Vector3(-hw + Wall + 0.015f, SafeH - 0.08f, SafeFront + 0.03f));
            Box(sDoor.transform, "Body", Vector3.zero, new Vector3(0.025f, 0.035f, 0.02f), "White");
            Cyl(sDoor.transform, "Plunger", new Vector3(0, 0, -0.016f), new Vector3(0.008f, 0.008f, 0.008f), "White", Quaternion.Euler(90, 0, 0));
            Sensor(sDoor, 4, AdmMachine.SafeDoorId, SensorWatch.Closed, "XP1.1-2");

            var sBag = Node("sens_bag", _root, new Vector3(0.06f, SafeH - 0.04f, 0.13f));
            Box(sBag.transform, "Body", Vector3.zero, new Vector3(0.035f, 0.02f, 0.025f), "White");
            Sensor(sBag, 5, "bag", SensorWatch.Installed, "XP1.3-4");

            var sLock = Node("sens_lock", _root, new Vector3(hw - Wall - 0.012f, 0.32f, SafeFront + 0.025f));
            Box(sLock.transform, "Body", Vector3.zero, new Vector3(0.02f, 0.035f, 0.025f), "White");
            Sensor(sLock, 9, AdmMachine.SafeDoorId, SensorWatch.Locked, "XP4.1-2");

            var sShutter = Node("sens_bag_shutter", _root, new Vector3(0.21f, SafeH - 0.075f, -0.07f));
            Box(sShutter.transform, "KBM", Vector3.zero, new Vector3(0.02f, 0.03f, 0.04f), "White");
            Sensor(sShutter, 11, "bag_shutter", SensorWatch.Faulty, "XP5.1-2");

            // ---- мешок с рамой (под зоной валидатора, правее центра)
            var bag = Node("bag", _root, new Vector3(0.06f, SafeH - 0.11f, -0.02f));
            bag.GetComponent<AdmComponent>().removedOffset = new Vector3(0, -0.2f, -0.6f);
            Box(bag.transform, "Frame", Vector3.zero, new Vector3(0.24f, 0.07f, 0.15f), "PlasticDark");
            Box(bag.transform, "FrameRed", new Vector3(0, 0.025f, -0.035f), new Vector3(0.20f, 0.012f, 0.04f), "Red");
            Box(bag.transform, "Cloth", new Vector3(0, -0.17f, 0.01f), new Vector3(0.25f, 0.28f, 0.19f), "Cloth");
            Box(bag.transform, "LabelPocket", new Vector3(0.03f, -0.15f, -0.086f), new Vector3(0.07f, 0.12f, 0.003f), "White");
            var shutter = Node("bag_shutter", bag.transform, new Vector3(0, 0.038f, 0.01f));
            Box(shutter.transform, "Shutter", Vector3.zero, new Vector3(0.20f, 0.008f, 0.10f), "Green");
            Box(shutter.transform, "Seal", new Vector3(0, -0.02f, -0.06f), new Vector3(0.008f, 0.06f, 0.008f), "Red");

            BuildDoor();
        }

        static void BuildDoor()
        {
            float w = SafeW, h = SafeH - 0.10f;
            // Шарнир на левой кромке, дверь открывается наружу (поворот вокруг Y на +100°)
            var door = Node(AdmMachine.SafeDoorId, _root, new Vector3(-SafeW / 2f, 0.08f + h / 2f, SafeFront - DoorT / 2f));
            var dc = door.GetComponent<AdmComponent>();
            dc.motion = MotionKind.Hinge; dc.axis = Vector3.up; dc.amount = 100f;
            var t = door.transform;
            Box(t, "Outer", new Vector3(w / 2f, 0, -0.005f), new Vector3(w, h, 0.012f), "Steel");
            Box(t, "Inner", new Vector3(w / 2f + 0.01f, 0, 0.012f), new Vector3(w - 0.06f, h - 0.06f, DoorT - 0.02f), "Steel");
            Box(t, "Shroud", new Vector3(w / 2f + 0.02f, 0.02f, DoorT / 2f - 0.002f), new Vector3(w - 0.14f, h - 0.14f, 0.004f), "Steel");
            // петли
            Cyl(t, "Hinge_Top", new Vector3(-0.004f, h / 2 - 0.08f, -0.02f), new Vector3(0.022f, 0.04f, 0.022f), "Steel");
            Cyl(t, "Hinge_Bottom", new Vector3(-0.004f, -h / 2 + 0.08f, -0.02f), new Vector3(0.022f, 0.04f, 0.022f), "Steel");
            // ригели: 4 на кромке замка, 2 сверху (выдвинуты — видны при открытой двери)
            for (int i = 0; i < 4; i++)
                Cyl(t, "Rigel_Side" + i, new Vector3(w - 0.005f, h / 2 - 0.08f - i * 0.1f, 0.02f), new Vector3(0.022f, 0.02f, 0.022f), "Chrome", Quaternion.Euler(0, 0, 90));
            for (int i = 0; i < 2; i++)
                Cyl(t, "Rigel_Top" + i, new Vector3(0.18f + i * 0.17f, h / 2 + 0.005f, 0.02f), new Vector3(0.022f, 0.02f, 0.022f), "Chrome");
            // наклейка «Место хранения стопорного винта»
            Box(t, "StopScrewLabel", new Vector3(0.08f, -h / 2 + 0.04f, DoorT / 2f + 0.001f), new Vector3(0.09f, 0.025f, 0.001f), "Orange");

            // клавиатура замка снаружи (центр ≈ 288 мм от левой кромки)
            var kp = Node("safe_keypad", t, new Vector3(0.288f, 0.0f, -0.018f));
            Cyl(kp.transform, "Ring", Vector3.zero, new Vector3(0.10f, 0.008f, 0.10f), "Chrome", Quaternion.Euler(90, 0, 0));
            Box(kp.transform, "Keys", new Vector3(0, 0.005f, -0.009f), new Vector3(0.055f, 0.06f, 0.006f), "PlasticDark");
            Box(kp.transform, "LedG", new Vector3(-0.035f, 0.02f, -0.009f), new Vector3(0.006f, 0.006f, 0.004f), "Green");
            Box(kp.transform, "LedR", new Vector3(0.035f, 0.02f, -0.009f), new Vector3(0.006f, 0.006f, 0.004f), "Red");

            // внутри двери: замок PS310 с «Кроной», плата шифрования
            var lk = Node("safe_lock", t, new Vector3(0.27f, 0.04f, DoorT / 2f + 0.012f));
            Box(lk.transform, "LockBody", Vector3.zero, new Vector3(0.14f, 0.075f, 0.022f), "Zinc");
            Box(lk.transform, "Rod_Top", new Vector3(-0.02f, 0.10f, -0.005f), new Vector3(0.24f, 0.02f, 0.006f), "Beige");
            Box(lk.transform, "Rod_Bottom", new Vector3(-0.02f, -0.12f, -0.005f), new Vector3(0.24f, 0.02f, 0.006f), "Beige");
            var kr = Node("krona", t, new Vector3(0.355f, 0.04f, DoorT / 2f + 0.026f));
            Box(kr.transform, "Battery", Vector3.zero, new Vector3(0.026f, 0.048f, 0.017f), "Cyan");
            var enc = Node("encryption_board", t, new Vector3(0.405f, 0.06f, DoorT / 2f + 0.01f));
            Box(enc.transform, "PCB", Vector3.zero, new Vector3(0.05f, 0.05f, 0.003f), "PcbBlack");
            Box(enc.transform, "Connectors", new Vector3(-0.018f, 0, 0.004f), new Vector3(0.012f, 0.04f, 0.006f), "White");
        }

        static void BuildHead()
        {
            var head = Group(_root, "Head");
            float y0 = SafeH, hw = HeadW / 2f;
            float depth = SafeBack - HeadFront;
            float zc = (SafeBack + HeadFront) / 2f;
            Box(head, "Floor", new Vector3(0, y0 + 0.005f, zc + 0.03f), new Vector3(HeadW, 0.01f, depth - 0.06f), "Steel");
            Box(head, "SideL", new Vector3(-hw + 0.005f, y0 + HeadH / 2, zc + 0.03f), new Vector3(0.01f, HeadH, depth - 0.06f), "Steel");
            Box(head, "SideR", new Vector3(hw - 0.005f, y0 + HeadH / 2, zc + 0.03f), new Vector3(0.01f, HeadH, depth - 0.06f), "Steel");
            Box(head, "Back", new Vector3(0, y0 + HeadH / 2, SafeBack - 0.005f), new Vector3(HeadW, HeadH, 0.01f), "Steel");
            Box(head, "Divider", new Vector3(-hw + SvcW + 0.006f, y0 + HeadH / 2, zc + 0.06f), new Vector3(0.004f, HeadH - 0.01f, depth - 0.12f), "Steel");

            var top = Node("top_cover", _root, new Vector3(0, y0 + HeadH - 0.004f, zc + 0.06f));
            top.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.25f, 0.25f);
            Box(top.transform, "Plate", Vector3.zero, new Vector3(HeadW, 0.008f, depth - 0.12f), "Steel");

            // ---- сервисная зона (левый ящик): выдвигается вперёд на 420 мм
            var sd = Node("service_drawer", _root, new Vector3(-hw + SvcW / 2f, y0, 0));
            var sdc = sd.GetComponent<AdmComponent>();
            sdc.motion = MotionKind.Slide; sdc.axis = Vector3.back; sdc.amount = 0.42f;
            var s = sd.transform;
            Box(s, "Tray", new Vector3(0, 0.012f, -0.04f), new Vector3(SvcW - 0.02f, 0.006f, 0.53f), "Steel");
            Panel(s, "FrontPanelLeft", SvcW, HeadH);
            Box(s, "CashierSticker", new Vector3(0.01f, 0.095f, HeadFront - 0.001f), new Vector3(SvcW - 0.04f, 0.05f, 0.001f), "White");
            // встроенный чековый принтер (версия 5 с принтером): слева внизу панели, выступает вперёд
            var prn = Group(s, "ReceiptPrinter");
            Box(prn, "Bezel", new Vector3(-0.075f, 0.04f, HeadFront - 0.02f), new Vector3(0.075f, 0.075f, 0.04f), "Panel");
            Box(prn, "Face", new Vector3(-0.075f, 0.04f, HeadFront - 0.041f), new Vector3(0.065f, 0.065f, 0.002f), "PlasticDark");
            Box(prn, "PaperSlot", new Vector3(-0.075f, 0.062f, HeadFront - 0.0425f), new Vector3(0.05f, 0.003f, 0.001f), "White");
            Box(prn, "Led", new Vector3(-0.046f, 0.066f, HeadFront - 0.0425f), new Vector3(0.004f, 0.004f, 0.001f), "Green");
            Cyl(s, "KeyCylinder", new Vector3(0.03f, 0.035f, HeadFront - 0.003f), new Vector3(0.022f, 0.004f, 0.022f), "Chrome", Quaternion.Euler(90, 0, 0));
            Box(s, "CableChain", new Vector3(0.09f, 0.03f, 0.1f), new Vector3(0.018f, 0.025f, 0.25f), "PlasticDark");

            var ups = Node("ups", s, new Vector3(-0.05f, 0.07f, -0.17f));
            Box(ups.transform, "Case", Vector3.zero, new Vector3(0.11f, 0.11f, 0.20f), "UpsBlack");
            Cyl(ups.transform, "PowerButton", new Vector3(0.025f, 0.03f, -0.101f), new Vector3(0.014f, 0.003f, 0.014f), "Chrome", Quaternion.Euler(90, 0, 0));
            Box(ups.transform, "LedYellow", new Vector3(-0.01f, 0.03f, -0.101f), new Vector3(0.005f, 0.005f, 0.002f), "Yellow");
            Box(ups.transform, "LedGreen", new Vector3(-0.02f, 0.03f, -0.101f), new Vector3(0.005f, 0.005f, 0.002f), "Green");
            Box(ups.transform, "LedRed", new Vector3(-0.03f, 0.03f, -0.101f), new Vector3(0.005f, 0.005f, 0.002f), "Red");
            var psu = Node("psu", s, new Vector3(0.055f, 0.04f, -0.17f));
            Box(psu.transform, "Case", Vector3.zero, new Vector3(0.095f, 0.05f, 0.20f), "Mesh");
            // по фото платы 1.4: стоит вертикально у стенки сервисной зоны, разъёмы J1/J2/XP6 снизу
            var mb = Node("mainboard", s, new Vector3(0.10f, 0.07f, 0.09f));
            mb.transform.localRotation = Quaternion.Euler(0, 0, 90);
            Box(mb.transform, "PCB", Vector3.zero, new Vector3(0.20f, 0.003f, 0.10f), "PcbPurple");
            Box(mb.transform, "MCU", new Vector3(0, 0.004f, 0), new Vector3(0.025f, 0.004f, 0.025f), "PcbBlack");
            Box(mb.transform, "RJ45", new Vector3(0.085f, 0.008f, -0.035f), new Vector3(0.02f, 0.015f, 0.02f), "Chrome");
            for (int i = 0; i < 3; i++)
                Box(mb.transform, "SW" + (i + 2), new Vector3(0.03f + i * 0.015f, 0.004f, -0.04f), new Vector3(0.008f, 0.005f, 0.008f), "Red");
            var cr = Node("cr2032", mb.transform, new Vector3(0.06f, 0.004f, 0.03f));
            Cyl(cr.transform, "Cell", Vector3.zero, new Vector3(0.02f, 0.0016f, 0.02f), "Chrome");
            var mc = Node("main_cable", s, new Vector3(-0.03f, 0.04f, 0.17f));
            Box(mc.transform, "Harness", Vector3.zero, new Vector3(0.14f, 0.015f, 0.03f), "PlasticDark");
            var uc = Node("ups_cable", s, new Vector3(-0.05f, 0.03f, -0.05f));
            Box(uc.transform, "DB9", Vector3.zero, new Vector3(0.035f, 0.015f, 0.02f), "Chrome");
            var df = Node("df_pi_06", s, new Vector3(0.06f, 0.03f, 0.03f));
            Box(df.transform, "Cable", Vector3.zero, new Vector3(0.012f, 0.012f, 0.05f), "White");

            // датчик сервисной зоны и защёлка PS-901 — в корпусе головы у фронта
            var sz = Node("sens_service_zone", _root, new Vector3(-hw + 0.03f, y0 + 0.07f, HeadFront + 0.09f));
            Box(sz.transform, "Latch", Vector3.zero, new Vector3(0.03f, 0.05f, 0.04f), "Zinc");
            Sensor(sz, 6, "service_drawer", SensorWatch.Closed, "XP19");

            // ---- зона валидатора (правый ящик)
            var vd = Node("validator_drawer", _root, new Vector3(hw - ValW / 2f, y0, 0));
            var vdc = vd.GetComponent<AdmComponent>();
            vdc.motion = MotionKind.Slide; vdc.axis = Vector3.back; vdc.amount = 0.25f;
            var v = vd.transform;
            Box(v, "Tray", new Vector3(0, 0.012f, -0.08f), new Vector3(ValW - 0.02f, 0.006f, 0.40f), "Steel");
            Panel(v, "FrontPanelRight", ValW, HeadH);
            Box(v, "Slot", new Vector3(-0.035f, HeadH - 0.012f, HeadFront + 0.03f), new Vector3(0.11f, 0.012f, 0.05f), "PlasticDark");
            Box(v, "Logo", new Vector3(-0.03f, 0.03f, HeadFront - 0.002f), new Vector3(0.13f, 0.014f, 0.002f), "PanelDark");

            var disp = Node("display_module", v, new Vector3(0.07f, 0.075f, HeadFront - 0.004f));
            Box(disp.transform, "Bezel", Vector3.zero, new Vector3(0.095f, 0.10f, 0.008f), "Panel");
            var screen = Box(disp.transform, "Screen", new Vector3(0, 0.025f, -0.0045f), new Vector3(0.072f, 0.042f, 0.001f), "Screen");
            for (int i = 0; i < 4; i++)
                Box(disp.transform, "Btn" + i, new Vector3(-0.033f + i * 0.022f, -0.012f, -0.005f), new Vector3(0.017f, 0.011f, 0.004f), "ButtonPink");
            Box(disp.transform, "PinPad", new Vector3(0, -0.038f, -0.005f), new Vector3(0.08f, 0.025f, 0.003f), "PanelDark");
            AddScreenText(disp.transform, screen.GetComponent<Renderer>());

            var val = Node("validator", v, new Vector3(-0.035f, 0.075f, -0.14f));
            val.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.22f, -0.1f);
            Box(val.transform, "Body", Vector3.zero, new Vector3(0.12f, 0.085f, 0.30f), "ValidatorBlack");
            Box(val.transform, "Logo", new Vector3(0, 0.0f, -0.151f), new Vector3(0.07f, 0.012f, 0.002f), "PanelDark");
            var rc = Node("validator_rear_cover", val.transform, new Vector3(0, 0, 0.152f));
            Box(rc.transform, "Cover", Vector3.zero, new Vector3(0.11f, 0.075f, 0.006f), "PlasticDark");

            var ped = Node("pedestal", v, new Vector3(-0.035f, 0.025f, -0.12f));
            ped.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.30f, -0.1f);
            Box(ped.transform, "Base", Vector3.zero, new Vector3(0.14f, 0.02f, 0.34f), "PlasticDark");
            Box(ped.transform, "Seal", new Vector3(0.06f, 0.012f, 0.16f), new Vector3(0.015f, 0.002f, 0.03f), "Green");
            var car = Node("carriage", ped.transform, new Vector3(0, -0.035f, 0.19f));
            Box(car.transform, "Body", Vector3.zero, new Vector3(0.13f, 0.08f, 0.05f), "PlasticDark");
            Cyl(car.transform, "Gear", new Vector3(0.07f, 0.02f, 0), new Vector3(0.035f, 0.006f, 0.035f), "Green", Quaternion.Euler(0, 0, 90));
            var ep = Node("end_plate", car.transform, new Vector3(-0.05f, -0.02f, -0.028f));
            Box(ep.transform, "SenseEnd", Vector3.zero, new Vector3(0.025f, 0.02f, 0.004f), "PcbGreen");
            Sensor(ep, 7, "carriage,bag", SensorWatch.Faulty, "XP20");

            // датчик положения валидатора: за валидатором, на кронштейне с двумя гайками
            var vp = Node("sens_validator_pos", _root, new Vector3(hw - ValW / 2f - 0.035f, y0 + 0.06f, 0.20f));
            Box(vp.transform, "Bracket", new Vector3(0, -0.015f, 0.01f), new Vector3(0.04f, 0.004f, 0.03f), "Zinc");
            Box(vp.transform, "KDN", Vector3.zero, new Vector3(0.025f, 0.035f, 0.02f), "White");
            Sensor(vp, 10, "validator_drawer", SensorWatch.Closed, "XP4.3-4");
        }

        static void Panel(Transform parent, string name, float w, float h)
        {
            Box(parent, name, new Vector3(0, h / 2f, HeadFront + 0.03f), new Vector3(w - 0.004f, h, 0.06f), "Panel");
        }

        static void BuildTerminal()
        {
            // По фото заказчика: терминал стоит сверху на крышке головы, справа сзади; рядом карта кассира
            float top = SafeH + HeadH;
            var term = Node("terminal", _root, new Vector3(0.13f, top + 0.025f, 0.02f));
            term.transform.localRotation = Quaternion.Euler(0, -8f, 0);
            Box(term.transform, "Body", Vector3.zero, new Vector3(0.08f, 0.045f, 0.19f), "PlasticDark");
            Box(term.transform, "Screen", new Vector3(0, 0.0235f, -0.045f), new Vector3(0.055f, 0.002f, 0.038f), "Screen");
            Box(term.transform, "Keys", new Vector3(0, 0.0235f, 0.025f), new Vector3(0.06f, 0.002f, 0.07f), "PanelDark");
            var card = Box(_root, "CashierCard", new Vector3(-0.05f, top + 0.001f, -0.02f), new Vector3(0.054f, 0.001f, 0.086f), "White", false);
            card.transform.localRotation = Quaternion.Euler(0, 12f, 0);
        }

        static void AddScreenText(Transform parent, Renderer backlight)
        {
            var go = new GameObject("ScreenText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-0.034f, 0.044f, -0.0052f);
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.fontSize = 48; tm.characterSize = 0.0011f; tm.lineSpacing = 0.86f;
            tm.anchor = TextAnchor.UpperLeft;
            tm.color = new Color(0.08f, 0.15f, 0.55f);
            tm.text = "";
            var ds = parent.gameObject.AddComponent<DisplayScreen>();
            ds.machine = _root.GetComponent<AdmMachine>();
            ds.text = tm;
            ds.backlight = backlight;
        }

        static void BuildCameraAndUi(GameObject adm)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<OrbitCamera>();
            orbit.target = adm.transform;
            orbit.targetOffset = new Vector3(0, 0.42f, -0.1f);
            var sel = camGo.AddComponent<Selector>();
            sel.cam = cam;

            var ui = new GameObject("HUD").AddComponent<DebugHud>();
            ui.machine = adm.GetComponent<AdmMachine>();
            ui.session = adm.GetComponent<TrainingSession>();
            ui.selector = sel;
            ui.orbit = orbit;
        }

        // ================================================================ утилиты

        static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        static GameObject Node(string id, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var c = go.AddComponent<AdmComponent>();
            if (!Defs.TryGetValue(id, out var d)) throw new Exception("Нет описания узла " + id);
            c.definition = d;
            c.removedOffset = new Vector3(0, 0.2f, -0.15f);
            return go;
        }

        static void Sensor(GameObject node, int bit, string watchId, SensorWatch watch, string line, bool invert = false)
        {
            var s = node.AddComponent<AdmSensor>();
            s.bit = bit; s.watchId = watchId; s.watch = watch; s.line = line; s.invert = invert;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, string mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(mat);
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 size, string mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = new Vector3(size.x, size.y / 2f, size.z);
            go.GetComponent<Renderer>().sharedMaterial = Mat(mat);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.AddComponent<BoxCollider>();
            return go;
        }

        static Material Mat(string key)
        {
            if (Mats.TryGetValue(key, out var m)) return m;
            var path = $"{MatDir}/M_{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(_shader); AssetDatabase.CreateAsset(m, path); }
            Color c; float metal = 0f, smooth = 0.35f; Color emit = Color.black;
            switch (key)
            {
                case "Tile": c = new Color(0.80f, 0.78f, 0.73f); smooth = 0.5f; break;
                case "Wall": c = new Color(0.88f, 0.88f, 0.86f); break;
                case "Steel": c = new Color(0.07f, 0.07f, 0.08f); smooth = 0.45f; break;
                case "Panel": c = new Color(0.62f, 0.66f, 0.73f); smooth = 0.3f; break;
                case "PanelDark": c = new Color(0.45f, 0.48f, 0.54f); break;
                case "PlasticDark": c = new Color(0.10f, 0.10f, 0.11f); break;
                case "ValidatorBlack": c = new Color(0.13f, 0.13f, 0.14f); smooth = 0.5f; break;
                case "Chrome": c = new Color(0.85f, 0.86f, 0.88f); metal = 1f; smooth = 0.9f; break;
                case "Zinc": c = new Color(0.66f, 0.67f, 0.68f); metal = 0.8f; smooth = 0.5f; break;
                case "Beige": c = new Color(0.62f, 0.57f, 0.46f); break;
                case "Rail": c = new Color(0.62f, 0.63f, 0.64f); metal = 0.3f; break;
                case "Rubber": c = new Color(0.05f, 0.05f, 0.05f); smooth = 0.1f; break;
                case "Cloth": c = new Color(0.06f, 0.06f, 0.07f); smooth = 0.05f; break;
                case "Green": c = new Color(0.12f, 0.62f, 0.25f); break;
                case "Red": c = new Color(0.82f, 0.12f, 0.10f); break;
                case "Orange": c = new Color(0.95f, 0.55f, 0.15f); break;
                case "Yellow": c = new Color(0.95f, 0.80f, 0.10f); break;
                case "Cyan": c = new Color(0.30f, 0.75f, 0.90f); break;
                case "Blue": c = new Color(0.15f, 0.35f, 0.80f); break;
                case "White": c = new Color(0.92f, 0.92f, 0.92f); break;
                case "UpsBlack": c = new Color(0.08f, 0.08f, 0.09f); break;
                case "Mesh": c = new Color(0.70f, 0.71f, 0.72f); metal = 0.6f; break;
                case "PcbPurple": c = new Color(0.42f, 0.20f, 0.62f); smooth = 0.6f; break;
                case "PcbBlack": c = new Color(0.05f, 0.05f, 0.06f); break;
                case "PcbGreen": c = new Color(0.10f, 0.45f, 0.20f); break;
                case "Screen": c = new Color(0.80f, 0.92f, 0.98f); emit = c * 0.5f; break;
                case "ButtonPink": c = new Color(0.98f, 0.90f, 0.95f); emit = new Color(0.25f, 0.18f, 0.22f); break;
                case "Wood": c = new Color(0.55f, 0.42f, 0.30f); break;
                default: c = Color.gray; break;
            }
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emit);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            Mats[key] = m;
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
