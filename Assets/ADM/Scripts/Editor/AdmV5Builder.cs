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
    /// компоновка — docs/kb/machine.md и фото заказчика в docs/kb/reference. Геометрия процедурная (этап 2): скруглённые корпуса,
    /// профили лицевых панелей по фото, наклейки и клавиатуры — текстуры из tools/art/make_textures.py.
    /// Оси: X вправо, Y вверх, фронт машины смотрит в −Z. 1 unit = 1 м.
    /// </summary>
    public static partial class AdmV5Builder
    {
        public const string ScenePath = "Assets/ADM/Scenes/Main.unity";
        const string DefDir = "Assets/ADM/Data/Components";
        const string MatDir = "Assets/ADM/Materials";

        // ---- габариты (м)
        const float SafeW = 0.485f, SafeH = 0.561f, SafeD = 0.45f, Wall = 0.03f;
        const float HeadW = 0.500f, HeadH = 0.119f, HeadFront = -0.390f;
        // глубина головы 615 мм, над дверцей выступает на 66 мм, сзади свисает на 99 мм (фото v5: v5_top_view сбоку, v5_front_printer_pax,
        // сверху 21.12 — три независимых решения). Координаты головы: задняя стенка z = +0,225; сейф строится в своих координатах и
        // целиком сдвигается вперёд на SafeShift.
        const float SafeShift = -0.115f;   // дверца на 50 мм позади лица панелей, сзади голова свисает на 87 мм: 50 + 450 + 87 = 587 (паспорт v5)
        // Голова v5 — 500×680×587 мм: 500 мм — ширина пластиковых панелей, стальной корпус и крышка уже, 485 мм, как сейф. Три фото v5
        // (pax, receipt, сверху), решённые вместе, дают 589 мм и 485/500 без подгонки. Начинка головы снималась с фото в масштабе
        // «корпус 500 мм» — ShrinkInterior приводит её к настоящему: x·0,97, глубина 615 → 587 от тыла панелей.
        const float BodyW = 0.485f, HeadRear = HeadFront + 0.587f, InKx = BodyW / HeadW;
        const float InKz = (0.587f - PanelD) / (SafeBack - HeadFront - PanelD), InCz = (1f - InKz) * (HeadFront + PanelD);
        static float MX(float x) => x * InKx;
        static float MZ(float z) => z * InKz + InCz;
        const float PanelD = 0.1043f; // глубина пластиковых лицевых панелей. Высота головы 119 мм и размеры панелей — решение по 4 фото v5
        // (tools/panels/panel_geom.py) и изометрия PNR_mestov5; общая высота 680 мм (паспорт) — сейф 561 + голова 119
        const float SafeFront = -SafeD / 2f, SafeBack = SafeD / 2f;
        // паз подключения на правом борту головы (изометрия руководства): глубина 49 мм, от 180 до 400 мм от передней кромки
        const float NicheD = 0.053f, NicheZ0 = -0.1415f, NicheZ1 = 0.094f; // паз подключения: −145…+94 мм (фото сверху 21.12, видео 22.12, фото pax)
        const float DoorSlab = 0.009f, DoorT = 0.0236f; // наружный лист 9 мм + основание; кожух поднимается на 48,6 мм над листом (по safe_door_bolts и v5_safe_open_door_bolts вместе)
        const float UzoBoxX0 = 0.1845f; // левая стенка короба УЗО в голове (фото сверху 22.12)
        const float ValAxisU = 0.0835f; // ось валидатора и канала кармана — от левой кромки панели валидатора (видео 22.12)
        const float SvcW = 0.240f, ValW = 0.257f; // ширины панелей по фронтальному чертежу v5 (PNR_mestov5 008-037), зазор 7 мм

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
            AdmMeshKit.Reset();
            ConfigureTextures();
            ConfigureQuality();

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _shader = temp.GetComponent<Renderer>().sharedMaterial.shader;
            UnityEngine.Object.DestroyImmediate(temp);

            foreach (var d in Spec()) SaveDef(d);
            var faults = KbImporter.Import(new HashSet<string>(ComponentIds()), report);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.52f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.39f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.25f);
            BuildRoom(report);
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
            MergeMachine(adm.transform, report);
            BakeReflections(report);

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
                        desc = "Рельсы 2×350 мм (T-06949)" },
                new D { id = "top_cover", name = "Верхняя крышка АДМ", zone = AdmZone.Head, rem = true, desc = "2 винта. Под ней датчик положения валидатора и скоба аварийного извлечения мешка" },
                N("sens_service_zone", "Датчик сервисной зоны", "", AdmZone.Head),
                N("sens_validator_pos", "Датчик положения валидатора (концевик KDN-1)", "T-06174", AdmZone.Head),

                // Сервисная зона
                new D { id = "ups", name = "ИБП EA200-450VA ver.2", pn = "T-07264", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOff = true, reqOpen = new[] { SD },
                        desc = "Кнопка включения АДМ. Светодиоды: жёлтый — выход, зелёный — сеть, красный — от батареи" },
                new D { id = "psu", name = "Блок питания T-120D (на откидной площадке)", pn = "T-06175", zone = AdmZone.ServiceDrawer, open = true, repl = true, meas = true, pOff = true, reqOpen = new[] { SD },
                        desc = "Лежит на площадке над главной платой; площадка на петлях откидывается вправо, как книжка — открывает доступ к плате" },
                new D { id = "mainboard", name = "Главная плата ADM MAIN 1.4 (GD32F450)", pn = "T-06863", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOff = true, reqOpen = new[] { SD, "psu" },
                        desc = "Кнопки SW2 «+», SW3 «–», SW4 «SET». Светодиод D2 — работа" },
                new D { id = "cr2032", name = "Батарейка CR2032 (XP8)", zone = AdmZone.ServiceDrawer, repl = true, meas = true, pOn = true, reqOpen = new[] { SD, "psu" },
                        desc = "Менять ТОЛЬКО на включённой плате" },
                new D { id = "usb_ext", name = "Удлинитель USB-B 0,3 м (порт для ноутбука)", pn = "T-07212", zone = AdmZone.ServiceDrawer, repl = true, reqOpen = new[] { SD }, desc = "Идёт от гнезда USB главной платы (XP13) к скобе у ИБП. Сюда подключают ноутбук с MAI. Порт притянут к скобе белой стяжкой." },
                new D { id = "main_cable", name = "Кабельная сборка сервисной зоны DF-PI-23", pn = "T-07187", zone = AdmZone.ServiceDrawer, repl = true, pOff = true, reqOpen = new[] { SD } },
                new D { id = "ups_cable", name = "Кабельная сборка ИБП (J1)", pn = "T-07209", zone = AdmZone.ServiceDrawer, repl = true, pOff = true, reqOpen = new[] { SD } },
                new D { id = "df_pi_06", name = "Кабель питания MagicBox DF-PI-06V3 (XP11)", pn = "T-06291", zone = AdmZone.ServiceDrawer, repl = true, pOff = true, reqOpen = new[] { SD } },

                // Зона валидатора
                new D { id = "validator", name = "Валидатор Moniron DS", pn = "T-06767", zone = AdmZone.ValidatorDrawer, rem = true, repl = true, clean = true, adj = true, pOff = true, reqOpen = new[] { VD },
                        desc = "Датчики ST1, ST2, UV, END, CIS. Переключатели: работа с АДМ 1-OFF 2-ON 3-OFF 4-ON" },
                new D { id = "validator_lid", name = "Крышка тракта валидатора", zone = AdmZone.ValidatorDrawer, open = true, clean = true, reqOpen = new[] { VD },
                        desc = "Верхняя половина валидатора с серой губой входа: откидывается назад на шарнире у задней панели. Внутри — тракт: ролики, датчики, стекло сканера CIS" },
                new D { id = "validator_rear_cover", name = "Задняя крышка валидатора DS STOPPER 2", pn = "T-06698", zone = AdmZone.ValidatorDrawer, repl = true, reqOpen = new[] { VD }, reqRem = new[] { "validator" } },
                new D { id = "pedestal", name = "Пьедестал валидатора V3", pn = "T-07001", zone = AdmZone.ValidatorDrawer, rem = true, repl = true, adj = true, reqOpen = new[] { VD },   // снимается при выдвинутой зоне и на включённом АДМ: так по регламенту меряют датчики каретки (заказчик, 23.12); валидатор снимать не нужно
                        desc = "Опломбирован (пломба на задний винт). Валидатор в пьедестале — на 2–3 мм дальше пьедестала" },
                new D { id = "carriage", name = "Каретка пьедестала V3", pn = "T-07002", zone = AdmZone.ValidatorDrawer, repl = true, clean = true, reqOpen = new[] { VD }, reqRem = new[] { "pedestal" } },
                new D { id = "end_plate", name = "Датчик каретки ADM END PLATE", pn = "T-06784", zone = AdmZone.ValidatorDrawer, repl = true, adj = true, meas = true, pOff = true, reqOpen = new[] { VD }, reqRem = new[] { "pedestal" },
                        desc = "LED + PHOTO + плата SENSE_END → XP20" },
                new D { id = "display_module", name = "Блок дисплея (ЖК, 4 кнопки, цифровая клавиатура)", pn = "T-06433", zone = AdmZone.ValidatorDrawer, repl = true, pOff = true, reqOpen = new[] { VD, SD } },

                new D { id = "zone_pawl", name = "Лапка-упор зоны валидатора", zone = AdmZone.ValidatorDrawer, open = true, reqOpen = new[] { VD },
                        desc = "Серая лапка на перегородке между зонами. Держит зону валидатора на первом упоре (≈30 см). Обычно лежит. Её передний конец поднимают рукой, только чтобы выдвинуть зону до конца (≈32 см), после этого она опускается под своим весом" },

                // Сейф
                new D { id = DOOR, name = "Дверь сейфа", zone = AdmZone.Safe, open = true, lck = true, clean = true, coll = true,
                        desc = "Сейф Valberg, класс 1 по ГОСТ Р 50862. Ригели: 4 на кромке замка, 2 сверху" },
                N("safe_keypad", "Клавиатура замка PS 300 (E31)", "T-06573", AdmZone.Safe),
                new D { id = "safe_handle", name = "Складная рукоятка замка", pn = "T-06737", zone = AdmZone.Safe, open = true,
                        desc = "Нижняя половина кольца — скоба, откидывается на себя. За неё кольцо поворачивают на 90°: после кода по часовой — открыть, против часовой до упора — закрыть" },
                new D { id = "anchor_plug_1", name = "Заглушка анкера (передняя левая)", zone = AdmZone.Safe, rem = true, reqOpen = new[] { DOOR }, desc = "Чёрная резиновая заглушка в полу сейфа; под ней сквозное отверстие для анкера, которым сейф крепят к полу" },
                new D { id = "anchor_plug_2", name = "Заглушка анкера (передняя правая)", zone = AdmZone.Safe, rem = true, reqOpen = new[] { DOOR }, desc = "Чёрная резиновая заглушка в полу сейфа; под ней сквозное отверстие для анкера, которым сейф крепят к полу" },
                new D { id = "anchor_plug_3", name = "Заглушка анкера (задняя левая)", zone = AdmZone.Safe, rem = true, reqOpen = new[] { DOOR }, desc = "Чёрная резиновая заглушка в полу сейфа; под ней сквозное отверстие для анкера, которым сейф крепят к полу" },
                new D { id = "anchor_plug_4", name = "Заглушка анкера (задняя правая)", zone = AdmZone.Safe, rem = true, reqOpen = new[] { DOOR }, desc = "Чёрная резиновая заглушка в полу сейфа; под ней сквозное отверстие для анкера, которым сейф крепят к полу" },
                new D { id = "door_cover", name = "Кожух двери сейфа (на винтах)", zone = AdmZone.Safe, rem = true, coll = true, reqOpen = new[] { DOOR },
                        desc = "Закрывает междверное пространство: замок PS310, тяги ригелей, плата шифрования. На АДМ v5 кожух на винтах (заказчик, 15.12.2026): снять — открутить винты, установить — закрутить" },
                new D { id = "krona", name = "Батарея «Крона» 9 В в замке", pn = "T-06280", zone = AdmZone.Safe, repl = true, meas = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "safe_lock", name = "Замок Promet PS310 с ригельной системой", pn = "T-06729", zone = AdmZone.Safe, repl = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "door_cover" } },
                new D { id = "encryption_board", name = "Плата шифрования замка KEY LOCK2", pn = "T-07210", zone = AdmZone.Safe, repl = true, pOff = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "door_cover" } },
                new D { id = "bag", name = "Денежный мешок с рамой", zone = AdmZone.Safe, rem = true, coll = true, reqOpen = new[] { DOOR } },
                new D { id = "bag_shutter", name = "Затвор (шторка) мешка", zone = AdmZone.Safe, repl = true, coll = true, reqOpen = new[] { DOOR },
                        desc = "Заменить = аварийное извлечение мешка (Manual_Bag_jam)" },
                new D { id = "sens_safe_door", name = "Датчик двери сейфа (концевик KDN-1)", pn = "T-06174", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "bag" },
                        desc = "Вверху левой стенки сейфа, под кожухом на 4 винтах" },
                new D { id = "sens_bag", name = "Датчик мешка (концевик KDN-1)", pn = "T-06174", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "bag" },
                        desc = "В глубине сейфа, врезан в заднюю стенку направляющих мешка. Задвинутый до конца мешок рамой нажимает толкатель" },
                new D { id = "sens_lock", name = "Датчик замка — микропереключатель SM5-03P-28G-G (в двери под кожухом)", pn = "T-06262", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR }, reqRem = new[] { "door_cover" } },
                new D { id = "sens_bag_shutter", name = "Датчик створки мешка (концевик KBM-1, н.з.)", pn = "T-06568", zone = AdmZone.Safe, repl = true, adj = true, meas = true, coll = true, reqOpen = new[] { DOOR },
                        desc = "На двери сейфа вверху у кромки замка, в нише кожуха. Проверяет, что створка мешка открыта до конца: 0 — открыта, 1 — нет" },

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

        static void BuildRoom(StringBuilder report)
        {
            var room = new GameObject("Room").transform;
            // Основное помещение: x WL…WR, z ZF…ZB (АДМ у задней стены). Справа за перегородкой с проёмом — соседний
            // кабинет x WR…WB2. Окно — в левой стене, проём без двери — в перегородке, z −2.3…−0.7.
            const float WL = -3.0f, WR = 2.5f, WB2 = 7.0f, ZF = -3.2f, ZB = 1.4f, H = 3f, T = 0.1f;
            float cxAll = (WL + WB2) / 2f, wAll = WB2 - WL, czAll = (ZF + ZB) / 2f, dAll = ZB - ZF;
            Box(room, "Floor", new Vector3(cxAll, -0.05f, czAll), new Vector3(wAll + 0.2f, 0.1f, dAll + 0.2f), "Tile", false, 0.002f);
            Box(room, "Ceiling", new Vector3(cxAll, H + 0.05f, czAll), new Vector3(wAll + 0.2f, 0.1f, dAll + 0.2f), "Ceiling", false, 0.002f);
            Box(room, "Wall_Back", new Vector3(cxAll, H / 2, ZB), new Vector3(wAll + 0.1f, H, T), "Wall", false, 0.002f);
            Box(room, "Wall_Front", new Vector3(cxAll, H / 2, ZF - 0.05f), new Vector3(wAll + 0.1f, H, T), "Wall", false, 0.002f);
            // левая стена с окном: проём z −1.25…0.05, y 0.85…2.15
            Box(room, "Wall_Left_A", new Vector3(WL, H / 2, (ZF - 1.25f) / 2f), new Vector3(T, H, -1.25f - ZF), "Wall", false, 0.002f);
            Box(room, "Wall_Left_B", new Vector3(WL, H / 2, (0.05f + ZB) / 2f), new Vector3(T, H, ZB - 0.05f), "Wall", false, 0.002f);
            Box(room, "Wall_Left_Low", new Vector3(WL, 0.425f, -0.6f), new Vector3(T, 0.85f, 1.3f), "Wall", false, 0.002f);
            Box(room, "Wall_Left_High", new Vector3(WL, 2.575f, -0.6f), new Vector3(T, 0.85f, 1.3f), "Wall", false, 0.002f);
            BuildWindow(room, WL);
            // перегородка с широким проёмом без двери в соседний кабинет: z −2.3…−0.7 (1.6 м), высота 2.3
            const float OZ0 = -2.3f, OZ1 = -0.7f, OH = 2.3f;
            Box(room, "Wall_Right_A", new Vector3(WR, H / 2, (ZF + OZ0) / 2f), new Vector3(T, H, OZ0 - ZF), "Wall", false, 0.002f);
            Box(room, "Wall_Right_B", new Vector3(WR, H / 2, (OZ1 + ZB) / 2f), new Vector3(T, H, ZB - OZ1), "Wall", false, 0.002f);
            Box(room, "Wall_Right_High", new Vector3(WR, (OH + H) / 2f, (OZ0 + OZ1) / 2f), new Vector3(T, H - OH, OZ1 - OZ0), "Wall", false, 0.002f);
            // дальняя стена соседнего кабинета
            Box(room, "Wall_Far", new Vector3(WB2, H / 2, czAll), new Vector3(T, H, dAll), "Wall", false, 0.002f);
            // плинтусы
            foreach (var (x0, x1) in new[] { (WL + 0.05f, WR - 0.05f), (WR + 0.05f, WB2 - 0.05f) })
            {
                Box(room, "Skirt_Back", new Vector3((x0 + x1) / 2f, 0.04f, ZB - 0.055f), new Vector3(x1 - x0, 0.08f, 0.012f), "Skirting", false);
                Box(room, "Skirt_Front", new Vector3((x0 + x1) / 2f, 0.04f, ZF + 0.006f), new Vector3(x1 - x0, 0.08f, 0.012f), "Skirting", false);
            }
            Box(room, "Skirt_Left", new Vector3(WL + 0.055f, 0.04f, czAll), new Vector3(0.012f, 0.08f, dAll - 0.1f), "Skirting", false);
            Box(room, "Skirt_Far", new Vector3(WB2 - 0.055f, 0.04f, czAll), new Vector3(0.012f, 0.08f, dAll - 0.1f), "Skirting", false);
            foreach (float sx in new[] { WR - 0.055f, WR + 0.055f })
            {
                Box(room, "Skirt_Part_A", new Vector3(sx, 0.04f, (ZF + OZ0) / 2f), new Vector3(0.012f, 0.08f, OZ0 - ZF), "Skirting", false);
                Box(room, "Skirt_Part_B", new Vector3(sx, 0.04f, (OZ1 + ZB) / 2f), new Vector3(0.012f, 0.08f, ZB - OZ1 - 0.1f), "Skirting", false);
            }
            // розетка 220 В на стене за АДМ (кабель питания идёт к нише на правом борту)
            Box(room, "Socket", new Vector3(0.45f, 0.32f, 1.342f), new Vector3(0.075f, 0.075f, 0.02f), "White", false);
            // картина в рамке с логотипом hendz holding — на стене за АДМ, выше машины (просьба заказчика)
            {
                var pic = Group(room, "Picture_Hendz");
                pic.localPosition = new Vector3(0f, 1.5f, ZB - T / 2f);
                const float PW = 0.48f, PH = 0.6f, FW = 0.028f, FD = 0.022f;
                foreach (var (p, sz) in new[] {
                    (new Vector3(0, PH / 2f - FW / 2f, -FD / 2f), new Vector3(PW, FW, FD)), (new Vector3(0, -PH / 2f + FW / 2f, -FD / 2f), new Vector3(PW, FW, FD)),
                    (new Vector3(-PW / 2f + FW / 2f, 0, -FD / 2f), new Vector3(FW, PH, FD)), (new Vector3(PW / 2f - FW / 2f, 0, -FD / 2f), new Vector3(FW, PH, FD)) })
                    Box(pic, "Frame", p, sz, "PlasticBlack", false, 0.003f);
                Box(pic, "Back", new Vector3(0, 0, -0.004f), new Vector3(PW - 0.01f, PH - 0.01f, 0.006f), "White", false, 0.001f);
                Decal(pic, "Print", new Vector3(0, 0, -0.0075f), new Vector2(PW - 2 * FW, PH - 2 * FW), "T_HendzPoster");
            }
            BuildFurniture(room);
            BuildOffice(room);
            if (NewYear) BuildXmasTree(room, WR - T / 2f, ZB - T / 2f);
            BuildWoman(room, report);
            BuildCollector(room, report);
            // светильник на потолке
            Box(room, "CeilingLamp", new Vector3(-0.3f, 2.99f, -0.5f), new Vector3(0.6f, 0.02f, 0.6f), "Lamp", false, 0.004f);

            // Солнце из окна (левая стена): свет проходит только через проём — пятно на полу, остальное — потолочный свет
            var sun = new GameObject("Window Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 0.9f; sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f; sun.shadowBias = 0.02f; sun.shadowNormalBias = 0.2f;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.transform.rotation = Quaternion.Euler(50, 60, 0); // пятно света ложится на пол у окна и край стола, на АДМ не попадает
            var fill = new GameObject("Fill Light").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.35f; fill.shadows = LightShadows.None; fill.renderMode = LightRenderMode.ForceVertex;
            fill.color = new Color(0.9f, 0.93f, 1f);
            fill.transform.rotation = Quaternion.Euler(28, -24, 0);
            var topl = new GameObject("Adm Top Light").AddComponent<Light>();
            topl.type = LightType.Directional; topl.intensity = 0.70f; topl.shadows = LightShadows.None; topl.renderMode = LightRenderMode.ForceVertex; topl.cullingMask = 1 << AdmLayer;
            topl.color = new Color(1f, 0.99f, 0.97f);
            topl.transform.rotation = Quaternion.Euler(45, 180, 0);   // от задней стенки вниз к двери: верх освещён, скос почти нет
            var ceil = new GameObject("Ceiling Light").AddComponent<Light>();
            ceil.type = LightType.Point; ceil.range = 6; ceil.intensity = 1.25f;
            ceil.color = new Color(1f, 0.98f, 0.95f);
            ceil.transform.position = new Vector3(-0.3f, 2.85f, -0.5f);
            Box(room, "CeilingLamp2", new Vector3(4.75f, 2.99f, -0.9f), new Vector3(0.6f, 0.02f, 0.6f), "Lamp", false, 0.004f);
            var ceil2 = new GameObject("Ceiling Light 2").AddComponent<Light>();
            ceil2.type = LightType.Point; ceil2.range = 6; ceil2.intensity = 1.2f;
            ceil2.color = new Color(1f, 0.98f, 0.95f);
            ceil2.transform.position = new Vector3(4.75f, 2.85f, -0.9f);
            var inner = new GameObject("Safe Inner Light").AddComponent<Light>();
            inner.type = LightType.Point; inner.range = 0.85f; inner.intensity = 0.7f;
            inner.transform.position = new Vector3(0.0f, 0.55f, 0.35f);
            MarkRoomStatic(room);
        }

        static void BuildWindow(Transform room, float wallX)
        {
            var w = Group(room, "Window");
            float x = wallX + 0.03f, zc = -0.6f, yc = 1.5f, W = 1.3f, H = 1.3f, f = 0.06f;
            Box(w, "Frame_Top", new Vector3(x, yc + H / 2 - f / 2, zc), new Vector3(0.07f, f, W), "WindowPvc", false, 0.004f);
            Box(w, "Frame_Bottom", new Vector3(x, yc - H / 2 + f / 2, zc), new Vector3(0.07f, f, W), "WindowPvc", false, 0.004f);
            Box(w, "Frame_A", new Vector3(x, yc, zc - W / 2 + f / 2), new Vector3(0.07f, H, f), "WindowPvc", false, 0.004f);
            Box(w, "Frame_B", new Vector3(x, yc, zc + W / 2 - f / 2), new Vector3(0.07f, H, f), "WindowPvc", false, 0.004f);
            Box(w, "Mullion", new Vector3(x, yc, zc), new Vector3(0.07f, H, 0.07f), "WindowPvc", false, 0.004f);
            Box(w, "Handle", new Vector3(x + 0.05f, yc, zc + 0.05f), new Vector3(0.02f, 0.12f, 0.02f), "WindowPvc", false, 0.006f);
            Box(w, "Sill", new Vector3(wallX + 0.13f, yc - H / 2 - 0.015f, zc), new Vector3(0.25f, 0.03f, W + 0.12f), "WindowPvc", false, 0.004f);
            // вид за окном: светлое небо и силуэты домов (самосветящийся квад снаружи, свет даёт «Window Sun»)
            var view = GameObject.CreatePrimitive(PrimitiveType.Quad);
            view.name = "OutsideView";
            view.transform.SetParent(w, false);
            view.transform.localPosition = new Vector3(wallX - 0.9f, 1.6f, zc);
            view.transform.localRotation = Quaternion.Euler(0, -90, 0);
            view.transform.localScale = new Vector3(4.5f, 3.2f, 1);
            UnityEngine.Object.DestroyImmediate(view.GetComponent<Collider>());
            var r = view.GetComponent<Renderer>();
            r.sharedMaterial = SkyMat();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Новогоднее убранство: ёлка с подарками. Убрано 02.01.2027 (заказчик); к следующему Новому году — поставить true.</summary>
        static readonly bool NewYear = false;

        /// <summary>Новогодняя ёлка в углу справа от АДМ (просьба заказчика 21.12.2026): ель с игрушками, гирляндой, мишурой
        /// и звездой; под ней подарки в обёртке с логотипом hendz holding, как на картине на стене.</summary>
        static void BuildXmasTree(Transform room, float wallX, float wallZ)
        {
            const float H = 1.85f, R = 0.56f;
            var g = Group(room, "XmasTree");
            g.position = new Vector3(wallX - R - 0.05f, 0, wallZ - R - 0.05f);
            g.rotation = Quaternion.Euler(0, 17f, 0);
            var rnd = new System.Random(2027);
            float Rf() => (float)rnd.NextDouble();

            // подставка: ведро с золотым ободком и белая «снежная» юбка
            Cyl(g, "TreeSkirt", new Vector3(0, 0.006f, 0), new Vector3(1.0f, 0.012f, 1.0f), "SnowFelt");
            MeshObj(g, "Bucket", AdmMeshKit.Lathe("xmas_bucket", new[] {
                new Vector2(0.001f, 0.012f), new Vector2(0.12f, 0.012f), new Vector2(0.15f, 0.25f), new Vector2(0.16f, 0.26f), new Vector2(0.001f, 0.26f) }, 48),
                Vector3.zero, Quaternion.Euler(-90f, 0, 0), "XmasRed", false);
            MeshObj(g, "BucketRim", AdmMeshKit.Torus(0.155f, 0.008f), new Vector3(0, 0.255f, 0), Quaternion.Euler(90f, 0, 0), "OrnGold", false);
            Cyl(g, "Soil", new Vector3(0, 0.258f, 0), new Vector3(0.29f, 0.006f, 0.29f), "Bark");
            Cyl(g, "Trunk", new Vector3(0, 0.3f, 0), new Vector3(0.05f, 0.25f, 0.05f), "Bark");

            // крона: тёмный внутренний конус (закрывает просветы) и лапы
            MeshObj(g, "CrownCore", AdmMeshKit.Lathe("xmas_core", new[] {
                new Vector2(0.001f, 0.3f), new Vector2(R * 0.62f, 0.34f), new Vector2(0.03f, H - 0.12f), new Vector2(0.001f, H - 0.1f) }, 32),
                Vector3.zero, Quaternion.Euler(-90f, 0, 0), "FirDark", false);
            var tips = new List<Vector3>();
            MeshObj(g, "Branches", AdmMeshKit.Fir("xmas_fir", H, R, 7, tips), Vector3.zero, Quaternion.identity, "FirNeedle", false);

            // шары на концах лап (через одну-две), крупнее внизу
            string[] orn = { "OrnRed", "OrnGold", "OrnSilver", "OrnGreen", "OrnBlue", "OrnRed", "OrnGold" };
            int oi = 0;
            for (int i = 0; i < tips.Count; i++)
            {
                if (Rf() > 0.55f) continue;
                var p = tips[i];
                float r = Mathf.Lerp(0.045f, 0.026f, p.y / H);
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "Ornament"; ball.transform.SetParent(g, false);
                ball.transform.localPosition = p + Vector3.down * r; ball.transform.localScale = Vector3.one * r * 2f;
                UnityEngine.Object.DestroyImmediate(ball.GetComponent<Collider>());
                ball.GetComponent<Renderer>().sharedMaterial = Mat(orn[oi++ % orn.Length]);
                Cyl(g, "OrnCap", p + Vector3.up * 0.004f, new Vector3(r * 0.45f, r * 0.35f, r * 0.45f), "OrnGold");
            }

            // гирлянда (провод с лампочками) и золотая мишура — спиралями по кроне
            Vector3 Spiral(float t, float turns, float phase, float k)
            {
                float y = Mathf.Lerp(0.42f, H - 0.18f, t);
                float r = (R * (1f - (y - 0.32f) / (H - 0.32f)) + 0.07f) * k;
                float a = phase + t * turns * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var wire = new List<Vector3>();
            for (int i = 0; i <= 240; i++) wire.Add(Spiral(i / 240f, 6f, 0f, 0.93f));
            MeshObj(g, "GarlandWire", AdmMeshKit.Tube("xmas_wire", wire.ToArray(), 0.0025f, 6, 2), Vector3.zero, Quaternion.identity, "FirDark", false);
            string[] bulbs = { "BulbWarm", "BulbRed", "BulbBlue", "BulbYellow", "BulbGreen" };
            for (int i = 0; i <= 120; i++)
            {
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "Bulb"; bulb.transform.SetParent(g, false);
                bulb.transform.localPosition = Spiral(i / 120f, 6f, 0f, 0.95f); bulb.transform.localScale = new Vector3(0.016f, 0.022f, 0.016f);
                UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
                var br = bulb.GetComponent<Renderer>(); br.sharedMaterial = Mat(bulbs[i % bulbs.Length]);
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var tinsel = new List<Vector3>();
            for (int i = 0; i <= 200; i++)
            {
                float t = i / 200f;
                var p = Spiral(t, 3.5f, 2.2f, 0.9f);
                p.y -= Mathf.Abs(Mathf.Sin(t * 3.5f * Mathf.PI * 2f * 2f)) * 0.04f;   // провисает между лапами
                tinsel.Add(p);
            }
            MeshObj(g, "Tinsel", AdmMeshKit.Tube("xmas_tinsel", tinsel.ToArray(), 0.011f, 8, 2), Vector3.zero, Quaternion.identity, "Tinsel", false);

            // звезда на макушке (лицом в комнату) и тёплый свет гирлянды
            MeshObj(g, "Star", AdmMeshKit.Star("xmas_star", 0.1f, 0.042f, 0.025f), new Vector3(0, H + 0.075f, 0), Quaternion.Euler(0, -17f - 20f, 0), "StarGold", false);
            Cyl(g, "StarStem", new Vector3(0, H - 0.005f, 0), new Vector3(0.025f, 0.05f, 0.025f), "OrnGold");
            var glow = new GameObject("Garland Glow").AddComponent<Light>();
            glow.transform.SetParent(g, false); glow.transform.localPosition = new Vector3(0, 0.95f, 0);
            glow.type = LightType.Point; glow.range = 1.3f; glow.intensity = 0.55f; glow.color = new Color(1f, 0.78f, 0.45f);
            glow.shadows = LightShadows.None;

            // подарки — перед ёлкой и сбоку, в обёртке с логотипом hendz (A — белая, B — зелёная)
            var gifts = new (Vector3 pos, Vector3 size, float yaw, string paper)[] {
                (new Vector3(-0.36f, 0, -0.42f), new Vector3(0.32f, 0.22f, 0.26f), 12f, "A"),
                (new Vector3(0.04f, 0, -0.55f), new Vector3(0.24f, 0.24f, 0.24f), -20f, "B"),
                (new Vector3(-0.62f, 0, -0.06f), new Vector3(0.18f, 0.30f, 0.18f), 30f, "A"),
                (new Vector3(0.40f, 0, -0.36f), new Vector3(0.42f, 0.12f, 0.30f), 8f, "B"),
                (new Vector3(0.41f, 0.12f, -0.37f), new Vector3(0.16f, 0.14f, 0.16f), 35f, "A"),
                (new Vector3(-0.58f, 0, -0.52f), new Vector3(0.20f, 0.16f, 0.20f), -5f, "B"),
                (new Vector3(-0.12f, 0, -0.2f), new Vector3(0.26f, 0.18f, 0.22f), -32f, "B"),
            };
            int gi = 0;
            foreach (var (pos, size, yaw, paper) in gifts)
            {
                var gb = Group(g, "Gift" + (++gi));
                gb.localPosition = pos; gb.localRotation = Quaternion.Euler(0, yaw, 0);
                // обёртка — шесть граней-наклеек, каждая лицом наружу и не зеркальная (у куба Unity часть граней зеркалит надписи)
                var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
                core.name = "Box"; core.transform.SetParent(gb, false);
                core.transform.localPosition = new Vector3(0, size.y / 2f, 0); core.transform.localScale = size - Vector3.one * 0.002f;
                core.GetComponent<Renderer>().sharedMaterial = Mat(paper == "A" ? "White" : "GiftRibbonGreen");
                string wt = "T_GiftHendz" + paper; const float e = 0.0004f;
                Vector3 c0 = new Vector3(0, size.y / 2f, 0);
                Decal(gb, "Wrap", c0 + new Vector3(0, 0, -size.z / 2f - e), new Vector2(size.x, size.y), wt, Quaternion.identity);
                Decal(gb, "Wrap", c0 + new Vector3(0, 0, size.z / 2f + e), new Vector2(size.x, size.y), wt, Quaternion.Euler(0, 180, 0));
                Decal(gb, "Wrap", c0 + new Vector3(-size.x / 2f - e, 0, 0), new Vector2(size.z, size.y), wt, Quaternion.Euler(0, 90, 0));
                Decal(gb, "Wrap", c0 + new Vector3(size.x / 2f + e, 0, 0), new Vector2(size.z, size.y), wt, Quaternion.Euler(0, -90, 0));
                Decal(gb, "Wrap", new Vector3(0, size.y + e, 0), new Vector2(size.x, size.z), wt, Quaternion.Euler(90, 0, 0));
                string rib = paper == "A" ? "GiftRibbonGreen" : "GiftRibbonWhite";
                const float rw = 0.026f;
                Box(gb, "Ribbon", new Vector3(0, size.y / 2f, 0), new Vector3(size.x + 0.003f, size.y + 0.003f, rw), rib, false, 0.0005f);
                Box(gb, "Ribbon", new Vector3(0, size.y / 2f, 0), new Vector3(rw, size.y + 0.003f, size.z + 0.003f), rib, false, 0.0005f);
                // бант: две петли и узелок
                float bs = Mathf.Clamp(Mathf.Min(size.x, size.z) * 0.16f, 0.022f, 0.04f);
                foreach (int sg in new[] { -1, 1 })
                {
                    var loop = MeshObj(gb, "BowLoop", AdmMeshKit.Torus(bs, 0.006f), new Vector3(sg * bs * 0.95f, size.y + bs * 0.55f, 0), Quaternion.Euler(0, 0, sg * 28f), rib, false);
                    loop.transform.localScale = new Vector3(1f, 0.7f, 2.2f);
                }
                var knot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                knot.name = "BowKnot"; knot.transform.SetParent(gb, false);
                knot.transform.localPosition = new Vector3(0, size.y + 0.008f, 0); knot.transform.localScale = new Vector3(0.022f, 0.016f, 0.028f);
                UnityEngine.Object.DestroyImmediate(knot.GetComponent<Collider>());
                knot.GetComponent<Renderer>().sharedMaterial = Mat(rib);
            }
            // ~250 мелких объектов (шары, лампочки, колпачки, ленты, банты, грани обёртки) — по материалам в несколько сеток:
            // сотни вызовов отрисовки (×3 прохода от точечных светильников) заметно роняли FPS на телефоне
            CombineByMaterial(g, "XmasTree");
        }

        /// <summary>Сливает все неподвижные сетки под root в одну сетку на материал (тени — как у исходных: включены, если были
        /// у кого-то в группе). Объекты со светом и компонентами поведения не трогаются. Коллайдеры исходников удаляются.</summary>
        static void CombineByMaterial(Transform root, string key)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var shadows = new Dictionary<Material, bool>();
            var drop = new List<GameObject>();
            var w2l = root.worldToLocalMatrix;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                if (mr.GetComponentsInChildren<MonoBehaviour>(true).Length > 0) continue;
                var mesh = mf.sharedMesh;
                for (int sm = 0; sm < mesh.subMeshCount && sm < mr.sharedMaterials.Length; sm++)
                {
                    var mat = mr.sharedMaterials[sm];
                    if (!groups.TryGetValue(mat, out var list)) { list = new List<CombineInstance>(); groups[mat] = list; shadows[mat] = false; }
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sm, transform = w2l * mr.transform.localToWorldMatrix });
                    if (mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadows[mat] = true;
                }
                drop.Add(mr.gameObject);
            }
            int n = 0;
            foreach (var kv in groups)
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                AdmMeshKit.Save($"comb_{key}_{n}", m);
                var go = new GameObject("Combined_" + kv.Key.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = kv.Key;
                r.shadowCastingMode = shadows[kv.Key] ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                n++;
            }
            foreach (var go in drop)
            {
                foreach (var c in go.GetComponents<Component>())
                    if (c is MeshRenderer || c is MeshFilter || c is Collider) UnityEngine.Object.DestroyImmediate(c);
            }
        }

        /// <summary>
        /// Аппарат собран из тысяч мелких деталей; каждая — отдельный вызов отрисовки (ещё по разу на точечный свет и карту теней), и на телефоне
        /// проседал FPS. Здесь детали, неподвижные друг относительно друга, сливаются в одну сетку на материал — отдельно внутри каждого узла.
        /// Граница группы — любой объект со скриптом (узел, клавиша, цепь…) или такой, на который ссылается поле скрипта (ригель, звено, экран):
        /// он двигается, снимается и подсвечивается как раньше. Объекты и коллайдеры остаются на месте, убирается только их собственная отрисовка.
        /// </summary>
        /// <summary>Проверка: ничто внутри головы не торчит сквозь заднюю стенку, борта и дно (зоны задвинуты).</summary>
        static bool InPedestal(Transform t) { for (; t != null; t = t.parent) if (t.name == "pedestal") return true; return false; }

        static void CheckPokes(Transform root, StringBuilder report)
        {
            EnergyChain.RefreshAll(); float zr = InCz + InKz * SafeBack - 0.0004f, xs = InKx * HeadW / 2f - 0.0004f; int n = 0;   // деталь не должна даже касаться наружной грани: иначе проступает чертой (сборка 135, задняя стенка)
            foreach (var gn in new[] { "service_drawer", "validator_drawer", "HeadInner" })
            {
                var g = root.Find(gn); if (g == null) continue;
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = mf.GetComponent<MeshRenderer>(); if (mf.sharedMesh == null || r == null || !r.enabled || mf.name.StartsWith("FrontPanel") || mf.name.StartsWith("Eth") || mf.name == "Coil") continue;   // панели, хвост Ethernet — снаружи; пружина сжимается
                    bool wall = gn == "HeadInner" && (mf.name.StartsWith("Back") || mf.name == "Floor" || mf.name.StartsWith("Side") || mf.name.StartsWith("Niche") || mf.name.StartsWith("Corner") || mf.name.StartsWith("Flange") || mf.name.StartsWith("FrontBar") || mf.name.StartsWith("UzoBox") || mf.name.StartsWith("HeadInnerWall") || mf.transform.parent.name == "ConnectionPanel");
                    if (wall) continue;
                    bool loose = mf.name.StartsWith("Floor") && gn == "HeadInner" || mf.name.StartsWith("Gear") || mf.name == "RackGear" || mf.name.StartsWith("RibbonB") || mf.name.StartsWith("LoomBlack") || InPedestal(mf.transform);   // эти законно уходят сквозь дно
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix; float mz = -9f, mx = 0f, ny = 9f;
                    foreach (var v in mf.sharedMesh.vertices) { var p = m.MultiplyPoint3x4(v); mz = Mathf.Max(mz, p.z); ny = Mathf.Min(ny, p.y); if (p.z > -0.27f) mx = Mathf.Max(mx, Mathf.Abs(p.x)); }
                    if (loose) ny = SafeH; if (mz <= zr && mx <= xs && ny >= SafeH - 0.0008f) continue;
                    if (n++ < 40) report.Append($"PROBE|poke|{gn}/{mf.name}: назад {(mz - zr) * 1000f:0.0} мм, вбок {(mx - xs) * 1000f:0.0} мм, вниз {(SafeH - 0.0008f - ny) * 1000f:0.0} мм\n");
                }
            }
            // сквозь лицевую панель сервиса: ничто из начинки не должно быть выше её скоса и впереди лица (лапка-упор в сборке 135)
            foreach (var fp in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (fp.name != "FrontPanelLeft") continue;
                var fb = new Bounds(); bool fst = true; var fm = root.worldToLocalMatrix * fp.transform.localToWorldMatrix;
                foreach (var v in fp.GetComponent<MeshFilter>().sharedMesh.vertices) { var p = fm.MultiplyPoint3x4(v); if (fst) { fb = new Bounds(p, Vector3.zero); fst = false; } else fb.Encapsulate(p); }
                float zf = fb.min.z, tg = 1f / Mathf.Tan(SlopeDeg * Mathf.Deg2Rad); var gi = root.Find("HeadInner"); if (gi == null) continue;
                foreach (var mf in gi.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = mf.GetComponent<MeshRenderer>(); if (mf.sharedMesh == null || r == null || !r.enabled) continue;
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix; float worst = -9f;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var p = m.MultiplyPoint3x4(v); if (p.x > fb.max.x - 0.001f || p.x < fb.min.x || p.z > zf + 0.060f || p.y < SafeH + 0.002f) continue;
                        worst = Mathf.Max(worst, Mathf.Max(zf - p.z, p.y - (SafeH + BeltH + Mathf.Max(0f, p.z - zf) * tg)));
                    }
                    if (worst > 0.0004f) { n++; report.Append($"PROBE|poke|{mf.name}: сквозь лицевую панель на {worst * 1000f:0.0} мм\n"); }
                }
            }
            report.Append($"PROBE|poke|итог: торчит деталей {n}\n");
        }

        /// <summary>Сборка для съёмки ролика (AdmCiBuild.BuildFilm).</summary>
        public static bool Film;
        const int AdmLayer = 8;
        static void MergeMachine(Transform root, StringBuilder report)
        {
            CheckPokes(root, report);
            // список деталей с местом и размером в осях аппарата, мм — по нему сводятся камеры фото
            foreach (var pr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var pb = pr.localBounds; var pc = root.InverseTransformPoint(pr.transform.TransformPoint(pb.center)); var ps = Vector3.Scale(pb.size, pr.transform.lossyScale); var pw = pr.transform; while (pw.parent != null && pw.parent != root) pw = pw.parent;
                report.Append(System.FormattableString.Invariant($"PART|{pw.name}|{pr.name}|{pc.x * 1000f:F1}|{pc.y * 1000f:F1}|{pc.z * 1000f:F1}|{ps.x * 1000f:F1}|{ps.y * 1000f:F1}|{ps.z * 1000f:F1}\n"));
            }
            var bounds = new HashSet<Transform> { root };
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null) continue;
                if (mb.transform.IsChildOf(root)) bounds.Add(mb.transform);
                var it = new SerializedObject(mb).GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var o = it.objectReferenceValue;
                    var tr = o is GameObject go ? go.transform : o is Component cm ? cm.transform : null;
                    if (tr != null && tr != root && tr.IsChildOf(root)) bounds.Add(tr);
                }
            }
            foreach (var l in root.GetComponentsInChildren<Light>(true)) bounds.Add(l.transform);
            foreach (var ec in root.GetComponentsInChildren<EnergyChain>(true)) foreach (Transform link in ec.transform) bounds.Add(link);   // цепь расставляет звенья сама, по порядку детей
            // ролик: клавиши замка сейфа нажимаются по одной
            foreach (var kp in root.GetComponentsInChildren<AdmComponent>(true)) if (kp.Id == "safe_keypad") foreach (Transform t in kp.transform) if (t.name.StartsWith("Key") || t.name.StartsWith("Led_")) bounds.Add(t);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("fp_") || Array.IndexOf(FilmKeep, t.name) >= 0) bounds.Add(t);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("TKey") || t.name == "TermLcd" || t.name == "TermPaper") bounds.Add(t);   // клавиши и экран терминала живые
            foreach (var n in MergeKeep) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) bounds.Add(t); }
            var groups = new Dictionary<(Transform, Material, bool), List<MeshRenderer>>();
            int before = 0; long tris = 0;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
                before++; for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) tris += mf.sharedMesh.GetIndexCount(k) / 3;
                if (bounds.Contains(mr.transform) || !mr.gameObject.activeInHierarchy || mr.sharedMaterials.Length != 1 || mr.sharedMaterial == null || mf.sharedMesh.subMeshCount != 1) continue;
                var own = mr.transform.parent; while (!bounds.Contains(own)) own = own.parent;
                var key = (own, mr.sharedMaterial, mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<MeshRenderer>();
                list.Add(mr);
            }
            int n2 = 0, after = before;
            foreach (var kv in groups)
            {
                if (kv.Value.Count < 2) continue;
                var (own, mat, sh) = kv.Key; var w2l = own.worldToLocalMatrix;
                var ci = new CombineInstance[kv.Value.Count];
                for (int k = 0; k < ci.Length; k++) ci[k] = new CombineInstance { mesh = kv.Value[k].GetComponent<MeshFilter>().sharedMesh, transform = w2l * kv.Value[k].transform.localToWorldMatrix };
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(ci, true, true);
                AdmMeshKit.Save($"adm_{n2++}", m);
                var go = new GameObject("Merged_" + mat.name); go.transform.SetParent(own, false); go.layer = own.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = sh ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var mr in kv.Value) { var mf = mr.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(mr); UnityEngine.Object.DestroyImmediate(mf); }
                after -= ci.Length - 1;
            }
            // аппарат — на своём слое: лампа соседней комнаты его не освещает и не добавляет прохода отрисовки
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.gameObject.layer == 0) t.gameObject.layer = AdmLayer;
            var l2 = GameObject.Find("Ceiling Light 2"); if (l2 != null) l2.GetComponent<Light>().cullingMask &= ~(1 << AdmLayer);
            int all = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            report.Append($"PROBE|perf|аппарат: отрисовок было {before}, стало {after}; треугольников {tris}; во всей сцене теперь {all}\n");
        }
        // эти группы прячут или двигают целиком снимки и программа — сливать их содержимое с соседями нельзя
        static readonly string[] MergeKeep = { "Cables", "TerminalCable", "TermCable", "ConduitClip", "EngineerCard", "SpareBag", "BagGuideBracket", "LanCable", "EthPlug", "EthCoupler", "LanPlug" };

        /// <summary>Неподвижная обстановка комнаты — статическое объединение отрисовки (Static Batching). Фигуры с
        /// поведением (кассир, инкассатор) и всё под ними исключаются.</summary>
        static void MarkRoomStatic(Transform room)
        {
            void Walk(Transform t)
            {
                if (t.GetComponent<MonoBehaviour>() != null || t.GetComponent<Animator>() != null) return;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                // соседний кабинет (за перегородкой x > 2,55): солнце из окна туда не попадает — стены уже затеняют его
                // целиком, поэтому тени мебели и растений там ничего не меняют в картинке, но их отрисовка в карту теней
                // роняла FPS, когда камера смотрит в тот кабинет. Принимать тени они продолжают.
                var rr = t.GetComponent<Renderer>();
                if (rr != null && rr.bounds.min.x > 2.55f && !t.name.StartsWith("Wall")) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (Transform c in t) Walk(c);
            }
            foreach (Transform c in room) Walk(c);
        }

        /// <summary>Соседний кабинет: два рабочих места у задней стены; офисные растения в обеих комнатах.</summary>
        static void BuildOffice(Transform room)
        {
            foreach (float dx in new[] { 3.7f, 5.7f })
            {
                var dg = Group(room, "OfficeDesk");
                dg.position = new Vector3(dx, 0, 1.0f);
                BuildDesk(dg);
                var cg = Group(room, "OfficeChair");
                cg.position = new Vector3(dx + 0.05f, 0, 0.42f);
                cg.rotation = Quaternion.Euler(0, dx < 5 ? 6f : -10f, 0);
                BuildChair(cg);
            }
            void Plant(string model, Vector3 pos, float height, float yaw)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ADM/Models/{model}.glb") == null) return;
                var pg = Group(room, "Plant_" + model);
                pg.position = pos; pg.rotation = Quaternion.Euler(0, yaw, 0);
                PlaceModel(model, pg, Vector3.zero, Quaternion.identity, height, 1);
            }
            Plant("plant_monstera", new Vector3(-2.62f, 0, -2.82f), 1.1f, 30f);
            Plant("plant_ficus", new Vector3(2.1f, 0, -2.82f), 1.4f, 0f);
            Plant("plant_monstera", new Vector3(6.6f, 0, -2.82f), 1.1f, 200f);
            Plant("plant_ficus", new Vector3(6.62f, 0, 0.95f), 1.4f, 90f);
        }

        static void BuildFurniture(Transform room)
        {
            // свои модели стола и стула (модели из Meshy выглядели «облезлыми»)
            var dg = Group(room, "Desk");
            // ближе к АДМ (левый борт АДМ на x ≈ −0,24): стол 1,2 м, зазор ≈0,25 м — дверь сейфа открывается вперёд и не задевает
            dg.position = new Vector3(-1.09f, 0, 1.0f);
            float topY = BuildDesk(dg);
            // лист на столе — бланк «Акт оказания услуг» (docx заказчика): по нажатию камера наезжает, открывается заполнение
            var papers = Box(dg, "Papers", new Vector3(-0.3f, topY + 0.002f, -0.08f), new Vector3(0.21f, 0.004f, 0.297f), "Paper", true, 0.001f);
            papers.AddComponent<Adm.PaperTarget>();
            Decal(papers.transform.parent, "ActPrint", papers.transform.localPosition + new Vector3(0, 0.0022f, 0), new Vector2(0.21f, 0.297f), "T_ActPaper", Quaternion.Euler(90, 0, 0));
            // открытый ноутбук с MAI — правее, ближе к АДМ, экраном к стулу
            var lap = Group(dg, "Laptop");
            lap.localPosition = new Vector3(0.18f, topY, -0.06f);
            lap.localRotation = Quaternion.Euler(0, 12f, 0);
            BuildLaptop(lap);
            lap.gameObject.AddComponent<LaptopTarget>(); // тап по ноутбуку открывает MAI
            var cg = Group(room, "Chair");
            cg.position = new Vector3(-1.0f, 0, 0.42f);
            cg.rotation = Quaternion.Euler(0, -8f, 0);
            BuildChair(cg);
        }

        /// <summary>Офисный стол 1200×600×750: ламинированная столешница (кромка ПВХ), чёрный металлокаркас 40×40, царги, фальшпанель сзади (+Z). Возвращает высоту верха.</summary>
        static float BuildDesk(Transform g)
        {
            const float W = 1.2f, D = 0.6f, T = 0.025f, H = 0.75f, L = 0.04f;
            float y0 = H - T;
            Box(g, "Top", new Vector3(0, y0 + T / 2f, 0), new Vector3(W, T, D), "Wood", true, 0.003f);
            Box(g, "EdgeBand", new Vector3(0, y0 + T / 2f, 0), new Vector3(W + 0.002f, T - 0.004f, D + 0.002f), "DeskEdge", false, 0.002f);
            float lx = W / 2f - 0.05f, lz = D / 2f - 0.05f;
            foreach (var p in new[] { new Vector2(-lx, -lz), new Vector2(lx, -lz), new Vector2(-lx, lz), new Vector2(lx, lz) })
            {
                Box(g, "Leg", new Vector3(p.x, (y0 - 0.008f) / 2f + 0.008f, p.y), new Vector3(L, y0 - 0.008f, L), "FrameBlack", false, 0.004f);
                Box(g, "Glide", new Vector3(p.x, 0.004f, p.y), new Vector3(L - 0.004f, 0.008f, L - 0.004f), "Rubber", false, 0.002f);
            }
            // царги под столешницей
            foreach (float sz in new[] { -lz, lz }) Box(g, "Apron", new Vector3(0, y0 - 0.03f, sz), new Vector3(2 * lx - L, 0.06f, 0.02f), "FrameBlack", false, 0.003f);
            foreach (float sx in new[] { -lx, lx }) Box(g, "Apron", new Vector3(sx, y0 - 0.03f, 0), new Vector3(0.02f, 0.06f, 2 * lz - L), "FrameBlack", false, 0.003f);
            // фальшпанель (к задней стене)
            Box(g, "Modesty", new Vector3(0, y0 - 0.22f, lz + 0.012f), new Vector3(2 * lx - L, 0.3f, 0.016f), "Wood", false, 0.002f);
            return H;
        }

        /// <summary>Офисный стул «ИЗО»: чёрная ткань, сиденье и спинка с мягкими скруглениями, гнутый чёрный каркас, заглушки на ножках. Сиденье смотрит в +Z.</summary>
        static void BuildChair(Transform g)
        {
            var seat = Box(g, "Seat", new Vector3(0, 0.475f, 0.01f), new Vector3(0.47f, 0.075f, 0.45f), "ChairFabric", true, 0.03f);
            seat.transform.localRotation = Quaternion.Euler(-3f, 0, 0);
            Box(g, "SeatShell", new Vector3(0, 0.432f, 0.01f), new Vector3(0.44f, 0.014f, 0.42f), "PlasticBlack", false, 0.006f).transform.localRotation = Quaternion.Euler(-3f, 0, 0);
            var back = Box(g, "Back", new Vector3(0, 0.79f, -0.215f), new Vector3(0.45f, 0.33f, 0.07f), "ChairFabric", true, 0.03f);
            back.transform.localRotation = Quaternion.Euler(-9f, 0, 0);
            Box(g, "BackCover", new Vector3(0, 0.788f, -0.252f), new Vector3(0.42f, 0.3f, 0.012f), "PlasticBlack", false, 0.006f).transform.localRotation = Quaternion.Euler(-9f, 0, 0);
            const float r = 0.0095f;
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = 0.215f * sx;
                // боковина: передняя ножка → под сиденьем → задняя ножка (одна гнутая труба)
                MeshObj(g, "FrameSide", AdmMeshKit.Tube("chair_side", new[] {
                    new Vector3(0, 0.012f, 0.23f), new Vector3(0, 0.2f, 0.215f), new Vector3(0, 0.395f, 0.2f), new Vector3(0, 0.425f, 0.16f),
                    new Vector3(0, 0.425f, -0.12f), new Vector3(0, 0.395f, -0.17f), new Vector3(0, 0.2f, -0.215f), new Vector3(0, 0.012f, -0.25f) }, r, 12, 6),
                    new Vector3(x, 0, 0), Quaternion.identity, "FrameBlack", false);
                // держатель спинки
                MeshObj(g, "BackPost", AdmMeshKit.Tube("chair_post", new[] {
                    new Vector3(0, 0.43f, -0.08f), new Vector3(0, 0.44f, -0.17f), new Vector3(0, 0.54f, -0.245f), new Vector3(0, 0.68f, -0.262f), new Vector3(0, 0.76f, -0.272f) }, 0.008f, 12, 6),
                    new Vector3(x * 0.82f, 0, 0), Quaternion.identity, "FrameBlack", false);
                foreach (var fz in new[] { 0.23f, -0.25f })
                    MeshObj(g, "Foot", AdmMeshKit.Lathe("chair_foot", new[] { new Vector2(0.0001f, 0.012f), new Vector2(0.0115f, 0.012f), new Vector2(0.0125f, 0.004f), new Vector2(0.011f, 0f), new Vector2(0.0001f, 0f) }, 24),
                        new Vector3(x, 0, fz), Quaternion.Euler(-90f, 0, 0), "PlasticBlack", false); // ось токарки Z → вверх
            }
            // поперечины под сиденьем
            foreach (float z in new[] { 0.12f, -0.1f })
                MeshObj(g, "CrossBar", AdmMeshKit.Tube("chair_cross", new[] { new Vector3(-0.215f, 0, 0), new Vector3(0.215f, 0, 0) }, 0.0075f, 10, 2), new Vector3(0, 0.425f, z), Quaternion.identity, "FrameBlack", false);
        }

        /// <summary>
        /// Модель из Meshy (GLB, импорт glTFast) в Assets/ADM/Models: масштаб — по целевому размеру вдоль оси fitAxis
        /// (0 — X, 1 — Y, 2 — Z, -1 — по наибольшей стороне), низ модели ставится в pos.y. Нет файла — null (остаётся процедурная).
        /// </summary>
        /// <summary>
        /// Матовый пластик вместо PBR-материалов из Meshy/glTF (у них завышены металличность и гладкость — «блестит»):
        /// стандартный шейдер, цвет и текстура цвета, карта нормалей переносятся, металличность 0, гладкость gloss.
        /// </summary>
        static void MatteModel(GameObject go, string name, float gloss)
        {
            int i = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    var src = mats[k];
                    if (src == null) continue;
                    var path = $"{MatDir}/M_{name}_{i++}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) { m = new Material(_shader); AssetDatabase.CreateAsset(m, path); }
                    Texture tex = null; Color col = Color.white; Texture nrm = null;
                    foreach (var p in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (tex == null && src.HasProperty(p)) tex = src.GetTexture(p);
                    foreach (var p in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (src.HasProperty(p)) { col = src.GetColor(p); break; }
                    foreach (var p in new[] { "normalTexture", "_BumpMap" }) if (nrm == null && src.HasProperty(p)) nrm = src.GetTexture(p);
                    m.SetColor("_Color", col);
                    m.SetTexture("_MainTex", tex);
                    m.SetFloat("_Metallic", 0f);
                    m.SetFloat("_Glossiness", gloss);
                    if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); } else m.DisableKeyword("_NORMALMAP");
                    EditorUtility.SetDirty(m);
                    mats[k] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        static GameObject PlaceModel(string name, Transform parent, Vector3 pos, Quaternion rot, float size, int fitAxis, StringBuilder report = null)
        {
            string path = $"Assets/ADM/Models/{name}.glb";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (src == null) { report?.Append($"PROBE|scene|модель {name}: нет ({path})\n"); return null; }
            var go = (GameObject)UnityEngine.Object.Instantiate(src);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rot;
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { UnityEngine.Object.DestroyImmediate(go); return null; }
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var ext = parent.InverseTransformVector(b.size);
            ext = new Vector3(Mathf.Abs(ext.x), Mathf.Abs(ext.y), Mathf.Abs(ext.z));
            float cur = fitAxis >= 0 ? ext[fitAxis] : Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
            float k = cur > 1e-5f ? size / cur : 1f;
            go.transform.localScale = Vector3.one * k;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var bottomCenter = parent.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            go.transform.localPosition = pos - bottomCenter;
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            report?.Append($"PROBE|scene|модель {name}: масштаб {k:0.###}\n");
            return go;
        }

        static Material SkyMat()
        {
            const string key = "Sky";
            if (Mats.TryGetValue(key, out var m)) return m;
            var path = $"{MatDir}/M_{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(_shader); AssetDatabase.CreateAsset(m, path); }
            var tex = Tex("T_WindowView");
            m.SetColor("_Color", Color.black);
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Glossiness", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(1.05f, 1.05f, 1.05f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            Mats[key] = m;
            return m;
        }

        static void ConfigureQuality()
        {
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = ShadowResolution.High;
                QualitySettings.shadowDistance = 8f;
                QualitySettings.shadowCascades = 2;
                QualitySettings.shadowCascade2Split = 0.18f;   // ближний каскад ≈1,4 м: у аппарата тени чёткие, видно зазоры в 5–7 мм
                QualitySettings.shadowProjection = ShadowProjection.StableFit;
                QualitySettings.antiAliasing = 4;
                QualitySettings.pixelLightCount = 3;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                QualitySettings.realtimeReflectionProbes = true;
            }
            QualitySettings.SetQualityLevel(cur, false);
        }

        /// <summary>
        /// Отражения: процедурная кубокарта «комнаты» (светлый потолок, стены, плиточный пол) как окружение по умолчанию.
        /// Без неё хром и металл отражают пустоту и выглядят чёрными.
        /// </summary>
        static void BakeReflections(StringBuilder report)
        {
            const int N = 64;
            const string path = "Assets/ADM/Materials/RoomReflection.cubemap";
            AssetDatabase.DeleteAsset(path);
            var cube = new Cubemap(N, TextureFormat.RGBA32, true);
            var ceil = new Color(0.98f, 0.98f, 0.97f); var wall = new Color(0.84f, 0.84f, 0.82f);
            var floorC = new Color(0.62f, 0.58f, 0.50f); var lamp = new Color(1.6f, 1.6f, 1.55f);
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        Color c;
                        if (face == CubemapFace.PositiveY) c = (Mathf.Abs(x - N / 2) < 10 && Mathf.Abs(y - N / 2) < 6) ? lamp : ceil;
                        else if (face == CubemapFace.NegativeY) c = floorC;
                        else
                        {
                            float v = 1f - y / (float)(N - 1); // в кубокарте строка 0 — верх грани
                            c = v < 0.38f ? Color.Lerp(floorC, wall, v / 0.38f * 0.4f) : Color.Lerp(wall, ceil, (v - 0.38f) / 0.62f);
                            if (face == CubemapFace.NegativeZ && v > 0.45f && v < 0.85f && x > 18 && x < 46) c = new Color(1.25f, 1.25f, 1.3f); // окно
                        }
                        px[y * N + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            AssetDatabase.CreateAsset(cube, path);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 0.68f;
            report.Append("PROBE|scene|отражения: кубокарта комнаты\n");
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
            SafeParts.Clear();
            foreach (Transform c in _root)      // сейф и всё, что в нём, — вперёд; УЗО с винтами — часть головы
                if (c.name != "uzo" && !c.name.StartsWith("WallScrew") && !c.name.StartsWith("HeadFloor")) { c.localPosition += new Vector3(0, 0, SafeShift); SafeParts.Add(c); }
            BuildHead();
            BuildTerminal();
            BuildFilmProps();   // реквизит нужен и ролику, и режиму «ПНР ГПБ»; в обычном режиме PnrMode его прячет
            return adm;
        }

        static void BuildSafe()
        {
            var body = Group(_root, "SafeBody");
            float hw = SafeW / 2f;
            const float R = 0.005f;
            // боковины и дно начинаются за притвором двери: притвор утоплен на 12,5 мм от лица рамки (safe_open_bag, safe_open_no_bag, bag_installed_spare_left вместе)
            const float LipZ = SafeFront + 0.0125f, BackIn = SafeBack - 0.0035f;
            Box(body, "Left", new Vector3(-hw + Wall / 2, SafeH / 2, (LipZ + SafeBack) / 2f), new Vector3(Wall, SafeH, SafeBack - LipZ), "Steel", true, 0.0010f);
            Box(body, "Right", new Vector3(hw - Wall / 2, SafeH / 2, (LipZ + SafeBack) / 2f), new Vector3(Wall, SafeH, SafeBack - LipZ), "Steel", true, 0.0010f);
            Box(body, "Back", new Vector3(0, SafeH / 2, (BackIn + SafeBack) / 2f), new Vector3(SafeW - 0.002f, SafeH - 0.002f, SafeBack - BackIn), "Steel", true, 0.0010f);   // задняя стенка — лист: глубина внутри по safe_open_no_bag
            // дно — лист вровень с кромкой притвора, в нём 4 сквозных отверстия Ø35 под анкеры, на дне отверстия виден пол (safe_open_no_bag)
            {
                const float ft = 0.0100f, hc = 0.0215f, fx = 0.2120f; float[] hx = { -0.1520f, 0.1520f }, hz = { -0.1210f, 0.1340f };
                void Fl(string n, float xa, float xb, float za, float zb2) =>
                    MeshObj(body, "Bottom" + n, AdmMeshKit.Plate("safe_floor129_" + n, new[] { new Vector2(xa, za), new Vector2(xb, za), new Vector2(xb, zb2), new Vector2(xa, zb2) }, ft, 'y'), new Vector3(0, FloorY - ft / 2f, 0), Quaternion.identity, "SteelInSafe", true);
                Fl("A", -fx, fx, LipZ, hz[0] - hc); Fl("B", -fx, fx, hz[0] + hc, hz[1] - hc); Fl("C", -fx, fx, hz[1] + hc, BackIn);
                for (int r = 0; r < 2; r++)
                {
                    float za = hz[r] - hc, zb2 = hz[r] + hc;
                    Fl("L" + r, -fx, hx[0] - hc, za, zb2); Fl("M" + r, hx[0] + hc, hx[1] - hc, za, zb2); Fl("R" + r, hx[1] + hc, fx, za, zb2);
                    for (int c = 0; c < 2; c++)
                    {
                        MeshObj(body, "FloorHole", AdmMeshKit.HolePlate("safe_hole136", hc, 0.0175f, 0.0140f), new Vector3(hx[c], FloorY, hz[r]), Quaternion.identity, "SteelInSafe", false);
                        Cyl(body, "FloorHoleBottom", new Vector3(hx[c], FloorY - 0.0136f, hz[r]), new Vector3(0.0352f, 0.0012f, 0.0352f), "Concrete");   // светлая стяжка видна на глубине ≈13 мм
                        var plug = Node("anchor_plug_" + (r * 2 + c + 1), body, new Vector3(hx[c], FloorY, hz[r]));
                        plug.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.06f, -0.12f);
                        MeshObj(plug.transform, "Cap", AdmMeshKit.Lathe("anchor_cap129", new[] {   // плоский «грибок» Ø40 с пологой фаской, снизу — юбка в отверстие
                            new Vector2(0.0140f, 0.0085f), new Vector2(0.0166f, 0.0080f), new Vector2(0.0168f, 0f), new Vector2(0.0203f, 0f), new Vector2(0.0203f, -0.0012f), new Vector2(0.0192f, -0.0030f), new Vector2(0.0165f, -0.0044f),
                            new Vector2(0.0110f, -0.0052f), new Vector2(0.0001f, -0.0054f) }, 48),
                            Vector3.zero, Quaternion.Euler(90, 0, 0), "Rubber", true);
                    }
                }
            }
            PlateWithHole(body, "Ceiling", -SafeW / 2f + 0.005f, SafeW / 2f - 0.005f, -SafeD / 2f + 0.002f, SafeD / 2f - 0.002f, InKx * PedHoleX0, InKx * PedHoleX1,
                InCz + InKz * PedHoleZ0 - SafeShift, InCz + InKz * PedHoleZ1 - SafeShift, SafeH - Wall / 2, Wall, "Steel");
            Box(body, "InnerLiner", new Vector3(0, (FloorY + SafeH - Wall) / 2f, BackIn - 0.0008f), new Vector3(SafeW - 2 * Wall, SafeH - Wall - FloorY, 0.0016f), "SteelInSafe", false, 0f);
            // внутри сейфа — молотковая эмаль (фото v5_safe_bag_box, safe_open_bag): облицовка боковин и потолка, ряд винтов
            // на левой стенке у фронта
            {
                float iz0 = LipZ + 0.001f, iz1 = BackIn - 0.0016f, iy0 = FloorY + 0.001f, iy1 = SafeH - Wall - 0.001f;
                foreach (float sx in new[] { -1f, 1f })
                    Box(body, "InnerSide", new Vector3(sx * (hw - Wall - 0.0006f), (iy0 + iy1) / 2f, (iz0 + iz1) / 2f), new Vector3(0.001f, iy1 - iy0, iz1 - iz0), "SteelInSafe", false, 0.0002f);
                Box(body, "InnerCeiling", new Vector3(0, iy1 - 0.0006f, (iz0 + iz1) / 2f), new Vector3(SafeW - 2 * Wall - 0.002f, 0.001f, iz1 - iz0), "SteelInSafe", false, 0.0002f);
            }
            BuildFrame(body);
            // ножки-опоры
            foreach (var p in new[] { new Vector2(-0.2f, -0.18f), new Vector2(0.2f, -0.18f), new Vector2(-0.2f, 0.18f), new Vector2(0.2f, 0.18f) })
                Box(body, "Foot", new Vector3(p.x, 0.002f, p.y), new Vector3(0.04f, 0.006f, 0.04f), "Rubber", false);
            // направляющие мешка под потолком — по четырём фото сейфа вместе (safe_open_bag, bag_installed_spare_left, v5_safe_bag_box, safe_open_no_bag).
            // Светлая щека вдоль сейфа, её передние 20 мм отогнуты наружу на 8 мм — заходная створка шириной ≈20 и высотой 52 мм; по низу щеки внутрь идёт
            // полка 27 мм, вниз от неё — губа 11 мм вдоль щеки и отдельный зуб 7×11 мм спереди, между ними паз 10 мм. h — от оси мешка
            foreach (float side in new[] { -1f, 1f })
            {
                var g = Group(body, side < 0 ? "BagRail_L" : "BagRail_R");
                g.localPosition = new Vector3(BagX, 0f, 0f);
                const float zf0 = -0.1650f, zb0 = -0.1460f, zEnd = 0.1700f, hF = 0.1157f, hW = 0.1073f, yTopW = 0.5200f, yLow = 0.4680f, yPl = 0.4775f, yLip = 0.4665f;
                float yaw = Mathf.Atan2(side * (hW - hF), zb0 - zf0) * Mathf.Rad2Deg, wl0 = Mathf.Sqrt((hF - hW) * (hF - hW) + (zb0 - zf0) * (zb0 - zf0)) + 0.0010f;
                MeshObj(g, "Wing", AdmMeshKit.Plate("bag_rail_wing133", new[] { new Vector2(-wl0 / 2f, yLow + 0.0030f), new Vector2(-wl0 / 2f + 0.0030f, yLow), new Vector2(wl0 / 2f, yLow), new Vector2(wl0 / 2f, yTopW), new Vector2(-wl0 / 2f + 0.0025f, yTopW), new Vector2(-wl0 / 2f, yTopW - 0.0025f) }, 0.0016f, 'x'),
                    new Vector3(side * (hF + hW) / 2f, 0, (zf0 + zb0) / 2f), Quaternion.Euler(0, yaw, 0), "BracketBeige", true);
                Box(g, "Web", new Vector3(side * hW, (yPl + SafeH - Wall) / 2f, (zb0 + zEnd) / 2f), new Vector3(0.0016f, SafeH - Wall - yPl, zEnd - zb0), "BracketMid", false, 0f);
                Box(g, "Shelf", new Vector3(side * (hW - 0.0065f), yPl - 0.0008f, (zb0 + zEnd) / 2f), new Vector3(0.0130f, 0.0016f, zEnd - zb0), "BracketMid", false, 0f);
                Box(g, "Lip", new Vector3(side * (hW - 0.0004f), (yPl + yLip) / 2f, zb0 + 0.0200f), new Vector3(0.0024f, yPl - yLip, 0.0400f), "Rail", false, 0.0004f);
                Box(g, "ShelfTooth", new Vector3(side * (hW - 0.0100f), (yPl + yLip) / 2f, zb0 + 0.0010f), new Vector3(0.0070f, yPl - yLip, 0.0020f), "Rail", false, 0.0004f);
                // упор в конце направляющей (есть на реальной машине — подтвердил заказчик)
                Box(g, "Stop", new Vector3(side * (hW - 0.0070f), yPl + 0.0060f, zEnd - 0.0040f), new Vector3(0.0120f, 0.0120f, 0.0060f), "Rail", false, 0.0005f);
            }
            // запасной мешок у левой стенки: рама стоит на ребре окном к двери, сложенный мешок за ней
            {
                var spare = Group(body, "SpareBag");
                // рама стоит на ребре: передним краем на заглушке анкера, задним на полу (safe_open_bag); снизу рамы — ткань, она лежит между рамой и левой стенкой
                spare.localScale = Vector3.one * BagK;
                spare.localPosition = new Vector3(-0.1900f + BagFrameH * BagK / 2f, FloorY + BagFrameW * BagK / 2f + 0.0032f, -0.1260f + BagFrameD * BagK / 2f);
                spare.localRotation = Quaternion.Euler(1.2f, 0, 0) * Quaternion.Euler(0, 0, -90);
                BuildBagFrame(spare, null, false);
                // сложенная ткань: мятый ком с заломами сверху вниз и перекинутой лямкой 27 мм
                MeshObj(spare, "SpareCloth", SpareClothMesh("spare_cloth132", false), Vector3.zero, Quaternion.identity, "BagCloth", true);
                MeshObj(spare, "SpareStrap", SpareClothMesh("spare_strap132", true), Vector3.zero, Quaternion.identity, "BagWeb", false);
            }
            // гофра с кабелем двери — строится после двери (BuildDoorConduit): дугой от левой стенки к двери у петель
            // УЗО — в голове справа у зоны валидатора; ввод питания — короб справа сзади
            // Фото заказчика 22.12: двухполюсный автомат стоит на неподвижной стенке головы за дисплейной частью панели
            // (справа от зоны валидатора), вверху у правого края, лицом вперёд; синие рычажки внизу; левее — два винта стенки.
            {
                float wz = -0.2955f;           // передняя плоскость стенки HeadInnerWallR
                // по фото 22.12: УЗО у правого края стенки (почти вплотную к борту), два винта левее — у левого края стенки
                float ux = 0.2305f, uy = SafeH + 0.0490f;
                // видео 22.12 (вид сверху): корпус УЗО — внутри короба (сверху в проёме видны его клеммы с проводами), через окно
                // в стенке наружу выходит только лицевой выступ с синими рычажками (≈1 см перед стенкой)
                // видео 22.12 (14,5 с, зона выдвинута, свет сбоку): передняя стенка короба — сплошная чёрная, из окна выступают
                // только синие рычажки на белом выступе; отдельного кожуха перед головой НЕТ (в сборке 110 был выдуман по
                // перспективе: стенку под поперечиной принял за коробку) — корпус УЗО целиком за стенкой
                var uzo = Node("uzo", _root, new Vector3(ux, uy, -0.2515f));
                Box(uzo.transform, "UZO", new Vector3(0.0007f, 0f, -0.0003f), new Vector3(0.0346f, 0.085f, 0.0460f), "White", true, 0.002f);
                foreach (float sz4 in new[] { -0.0190f, -0.0030f, 0.0120f }) Box(uzo.transform, "UZO_SideSlot", new Vector3(-0.0168f, 0.0375f, sz4), new Vector3(0.0004f, 0.0050f, 0.0030f), "TermGrey", false, 0f);
                Box(uzo.transform, "UZO_SideWall", new Vector3(-0.0200f, -0.0153f, -0.0088f), new Vector3(0.0014f, 0.0545f, 0.0696f), "ShelfBlack", false, 0f);   // белый бок виден сверху на 30 мм, ниже к нему примыкает чёрный лист (видео 2 с, фото 1)
                Decal(uzo.transform, "UZO_Top", new Vector3(0.0007f, 0.0427f, -0.0003f), new Vector2(0.0340f, 0.0452f), "T_UzoTop", Quaternion.Euler(90, 0, 0));
                // лицо (видео 14,5 с, крупно; вылет рычага — по фото 1): белый скос вперёд-вниз и один сплошной синий рычаг почти на всю ширину
                // вылет 5–6 мм от стенки: по фото 1, видео 11 и 14,5 с и фото с выдвинутыми зонами (24.12 было 7–9 — сверху белая полоса выходила втрое толще настоящей)
                MeshObj(uzo.transform, "UZO_Front", AdmMeshKit.Plate("uzo_front192", new[] { new Vector2(-0.0215f, 0.0225f), new Vector2(-0.0477f, 0.0225f), new Vector2(-0.0488f, 0.0214f), new Vector2(-0.0496f, 0f), new Vector2(-0.0488f, -0.0214f), new Vector2(-0.0477f, -0.0225f), new Vector2(-0.0215f, -0.0225f) }, 0.0344f, 'x'), new Vector3(-0.0019f, 0, 0), Quaternion.identity, "White", true);
                Decal(uzo.transform, "UZO_Face", new Vector3(-0.0019f, 0f, -0.0499f), new Vector2(0.0340f, 0.0430f), "T_UzoFace", Quaternion.identity);
                {   // рычаг: спереди скруглён, 32 мм из 34; два прямоугольных гнезда на скруглении
                    var ul = new List<Vector2> { new Vector2(-0.0484f, 0.0056f), new Vector2(-0.0530f, 0.0056f) }; for (int i = 1; i < 12; i++) { float ua = i / 12f * Mathf.PI; ul.Add(new Vector2(-0.0530f - 0.0054f * Mathf.Sin(ua), 0.0056f * Mathf.Cos(ua))); }
                    ul.Add(new Vector2(-0.0530f, -0.0056f)); ul.Add(new Vector2(-0.0484f, -0.0056f));
                    MeshObj(uzo.transform, "UZO_Lever", AdmMeshKit.Plate("uzo_lever192", ul.ToArray(), 0.0318f, 'x'), new Vector3(-0.0010f, -0.0045f, 0), Quaternion.identity, "UzoBlue", true);
                }
                foreach (float lx in new[] { -0.0055f, 0.0055f }) Box(uzo.transform, "UZO_LeverSlot", new Vector3(-0.0010f + lx, -0.0045f + 0.0056f * 0.42f, -0.0530f - 0.0054f * 0.9075f), new Vector3(0.0042f, 0.0026f, 0.0005f), "Void", false, 0f).transform.localRotation = Quaternion.Euler(25f, 0, 0);
                // дно головы выходит вперёд, под панель: чёрная полка до 64 мм от лица панелей, на ней головка заклёпки (фото 1 и видео 14,5 с)
                Box(_root, "HeadFloorLip", new Vector3(0.2053f, SafeH + 0.0010f, -0.3122f), new Vector3(0.0846f, 0.0022f, 0.0596f), "SteelHammer", false, 0f);
                Cyl(_root, "HeadFloorRivet", new Vector3(0.2232f, SafeH + 0.0028f, -0.3203f), new Vector3(0.0078f, 0.0016f, 0.0078f), "PlasticDark");
                foreach (float wy2 in new[] { 0.0668f, 0.0253f })
                    PanScrew(_root, "WallScrew", new Vector3(0.1933f, SafeH + wy2, wz - 0.0002f), 0.0072f, 30f, Quaternion.Euler(-90, 0, 0));
            }

            // ---- датчики сейфа
            // KDN-1 двери: стоит за чёрной пластиной слева вверху проёма, наружу выходят только белый воротник Ø13 и толкатель (фото v5_safe_bag_box
            // и safe_open_bag; место — пересечение лучей двух фото с невязкой 0,4 px)
            var sDoor = Node("sens_safe_door", _root, new Vector3(-0.1799f, 0.4644f, SafeFront + 0.0715f));
            Box(sDoor.transform, "SwitchPlate", new Vector3(-0.0095f, 0.0201f, 0.0010f), new Vector3(0.0449f, 0.0932f, 0.0020f), "SteelHammer", true, 0.0005f);
            // короб датчика от стенки сейфа: 45 мм шириной, 93 высотой и ≈145 вглубь, лицо в шагрень, боковина и низ гладкие; гофра выходит снизу
            // (v5_safe_bag_box и safe_open_bag: задний край короба на −8 мм, гофра в 98 мм от середины сейфа, у переднего края точка-углубление)
            Box(sDoor.transform, "SwitchHousing", new Vector3(-0.0096f, 0.0199f, 0.0735f), new Vector3(0.0445f, 0.0925f, 0.1440f), "SteelInSafe", true, 0.0008f);
            Cyl(sDoor.transform, "SwitchHousingDimple", new Vector3(0.0127f, -0.0084f, 0.0285f), new Vector3(0.0034f, 0.0003f, 0.0034f), "Void", Quaternion.Euler(0, 0, 90));
            Cyl(sDoor.transform, "Collar", new Vector3(0, 0, -0.0012f), new Vector3(0.0132f, 0.0026f, 0.0132f), "White", Quaternion.Euler(90, 0, 0));
            Cyl(sDoor.transform, "Plunger", new Vector3(0, 0, -0.0075f), new Vector3(0.0074f, 0.0115f, 0.0074f), "White", Quaternion.Euler(90, 0, 0));
            Sensor(sDoor, 4, AdmMachine.SafeDoorId, SensorWatch.Closed, "XP1.1-2");

            // KDN-1 мешка: в задней стенке направляющих, толкателем к двери (три фото пятой версии от заказчика 26.12).
            // Начало координат — лицо белой планки против толкателя; рама мешка (задняя стенка z = 0,146) стоит на его конце
            var sBag = Node("sens_bag", _root, new Vector3(BagX - 0.0013f, 0.5095f, 0.1580f));
            sBag.GetComponent<AdmComponent>().removedOffset = new Vector3(0, -0.1100f, -0.3600f);
            {
                var kt = sBag.transform; Vector2 K(float mx, float mz) => new Vector2(mx * 0.001f, mz * 0.001f);
                Box(kt, "BagSwitchPlate", new Vector3(0, 0, 0.0008f), new Vector3(0.0420f, 0.0165f, 0.0016f), "White", true, 0.0004f);
                MeshObj(kt, "BagSwitchBody", AdmMeshKit.Plate("bag_kdn212", new[] { K(-16.8f, 1.5f), K(14.6f, 1.5f), K(12.6f, 16.6f), K(11.4f, 19f), K(9.6f, 20.5f), K(7.6f, 21.4f), K(-16.8f, 21.4f) }, 0.0136f, 'y'), Vector3.zero, Quaternion.identity, "White", true);
                foreach (var (rx, rz) in new[] { (-14.0f, 5.4f), (-14.0f, 17.2f), (9.6f, 7.4f) }) Cyl(kt, "BagSwitchBoss", new Vector3(rx * 0.001f, -0.0070f, rz * 0.001f), new Vector3(0.0030f, 0.0006f, 0.0030f), "White");
                Cyl(kt, "BagSwitchCollar", new Vector3(0.0044f, 0, -0.0021f), new Vector3(0.0092f, 0.0042f, 0.0092f), "White", Quaternion.Euler(90, 0, 0));
                Cyl(kt, "BagSwitchPlunger", new Vector3(0.0044f, 0, -0.0069f), new Vector3(0.0064f, 0.0058f, 0.0064f), "White", Quaternion.Euler(90, 0, 0));
                MeshObj(kt, "BagSwitchTip", AdmMeshKit.Lathe("vps_tip128", new[] { new Vector2(0.0032f, 0f), new Vector2(0.0030f, -0.0010f), new Vector2(0.0022f, -0.0019f), new Vector2(0.0010f, -0.0024f), new Vector2(0.00001f, -0.0025f) }, 20), new Vector3(0.0044f, 0, -0.0097f), Quaternion.identity, "White", false);
                // пятая версия (три фото заказчика 26.12): концевик врезан в светлую молотковую заднюю стенку направляющей, снаружи только белая планка и толкатель;
                // корпус, провода и крепёж — за стенкой. Размеры — от планки 42×16,5 мм на тех же фото (6,55 px/мм)
                {
                    const float hW = 0.1073f, zr = 0.1596f, yPl = 0.4775f, yLip = 0.4660f, yTop = 0.5289f; float hi = hW - 0.0008f, wy = sBag.transform.localPosition.y;
                    var gr = Group(_root, "BagGuideRear"); gr.localPosition = new Vector3(BagX, 0f, 0f); Vector2 Q(float mx, float mz) => new Vector2(mx, mz);
                    Box(gr, "RearWall", new Vector3(0, (yPl + yTop) / 2f, zr + 0.0008f), new Vector3(2f * hi, yTop - yPl, 0.0016f), "BracketHammer", true, 0f);
                    // нижняя полоса стенки, под ней отгиб вперёд; по бокам отгиб переходит в лапы под полками (≈50 мм, концы скошены и скруглены)
                    Box(gr, "RearBand", new Vector3(0, (yPl + yLip) / 2f, zr + 0.0012f), new Vector3(2f * hi, yPl - yLip, 0.0016f), "BracketHammer", false, 0f);
                    Box(gr, "RearSeam", new Vector3(0, yPl, zr - 0.0001f), new Vector3(2f * hi, 0.0005f, 0.0004f), "BracketShade", false, 0f);
                    MeshObj(gr, "RearFlange", AdmMeshKit.Plate("bag_rear_flange218", new[] { Q(-hi, zr), Q(-hi, zr - 0.0470f), Q(-hi + 0.0040f, zr - 0.0500f), Q(-hi + 0.0090f, zr - 0.0480f), Q(-hi + 0.0120f, zr - 0.0300f), Q(-hi + 0.0190f, zr - 0.0100f),
                        Q(hi - 0.0190f, zr - 0.0100f), Q(hi - 0.0120f, zr - 0.0300f), Q(hi - 0.0090f, zr - 0.0480f), Q(hi - 0.0040f, zr - 0.0500f), Q(hi, zr - 0.0470f), Q(hi, zr) }, 0.0016f, 'y'), new Vector3(0, yLip + 0.0008f, 0), Quaternion.identity, "BracketHammer", false);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        MeshObj(gr, "RearTab", AdmMeshKit.Plate("bag_rear_tab218", new[] { Q(zr, yPl), Q(zr - 0.0500f, yPl), Q(zr - 0.0500f, yLip + 0.0050f), Q(zr - 0.0485f, yLip + 0.0015f), Q(zr - 0.0450f, yLip), Q(zr, yLip) }, 0.0016f, 'x'), new Vector3(sd * (hi + 0.0002f), 0, 0), Quaternion.identity, "BracketHammer", false);
                        Cyl(gr, "ReliefHole", new Vector3(sd * (hi - 0.0016f), yLip + 0.0032f, zr - 0.0001f), new Vector3(0.0030f, 0.0004f, 0.0030f), "Void", Quaternion.Euler(90, 0, 0));
                        // вырезы у верха стенки: за ними лапки с ответной детали (скос к середине) и гайки на шпильках
                        float xc = sd * 0.0515f, yb = wy + 0.0083f, ch = yTop - yb;
                        Box(gr, "Cutout", new Vector3(xc, yb + ch / 2f, zr - 0.0002f), new Vector3(0.0252f, ch, 0.0004f), "Void", false, 0f);
                        float xo = 0.0122f, tb = 0.0016f; var tab = new[] { Q(-sd * -xo, tb), Q(-sd * (xo - 0.0062f), tb), Q(-sd * (xo - 0.0010f), tb + 0.0056f), Q(-sd * (xo - 0.0010f), ch), Q(-sd * -xo, ch) };
                        MeshObj(gr, "CutoutTab", AdmMeshKit.Plate("bag_cut_tab218" + (sd < 0 ? "L" : "R"), tab, 0.0004f, 'z'), new Vector3(xc, yb, zr - 0.0005f), Quaternion.identity, "BracketHammer", false);
                        Cyl(gr, "CutoutNut", new Vector3(xc + sd * 0.0042f, yTop - 0.0026f, zr - 0.0070f), new Vector3(0.0098f, 0.0052f, 0.0098f), "Zinc"); Cyl(gr, "CutoutStud", new Vector3(xc + sd * 0.0042f, yTop - 0.0066f, zr - 0.0070f), new Vector3(0.0056f, 0.0040f, 0.0056f), "Zinc");
                        // продольный паз в щеке под штыри мешка: скруглён сзади, на конце сквозное отверстие Ø20
                        float xw = sd * (hW - 0.0009f), yg = 0.4965f, zh = zr - 0.0340f; var side = Quaternion.Euler(0, 0, 90);
                        foreach (float e in new[] { -1f, 1f }) Box(gr, "GrooveEdge", new Vector3(xw, yg + e * 0.0116f, (zh - 0.1400f) / 2f), new Vector3(0.0003f, 0.0005f, zh + 0.1400f), "BracketShade", false, 0f);
                        var arc = new List<Vector3>(); for (int q = 0; q <= 14; q++) { float t = -Mathf.PI / 2f + Mathf.PI * q / 14f; arc.Add(new Vector3(xw, yg + 0.0116f * Mathf.Sin(t), zh + 0.0116f * Mathf.Cos(t))); }
                        MeshObj(gr, "GrooveEnd", AdmMeshKit.Tube("bag_groove218" + (sd < 0 ? "L" : "R"), arc.ToArray(), 0.0003f, 6, 2), Vector3.zero, Quaternion.identity, "BracketShade", false);
                        Cyl(gr, "GrooveHole", new Vector3(xw - sd * 0.0001f, yg, zh), new Vector3(0.0202f, 0.0004f, 0.0202f), "BracketShade", side); Cyl(gr, "GrooveHoleIn", new Vector3(xw - sd * 0.0002f, yg, zh + 0.0012f), new Vector3(0.0174f, 0.0004f, 0.0174f), "BracketMid", side);
                    }
                }
            }
            Sensor(sBag, 5, "bag", SensorWatch.Installed, "XP1.3-4");

            // датчик замка — белый концевик в двери под кожухом (фото safe_door_bolts.jpg); в BuildDoor переносится в дверь
            var sLock = Node("sens_lock", _root, new Vector3(hw - Wall - 0.012f, 0.32f, SafeFront + 0.025f));
            _sensLock = sLock;
            // Микропереключатель с лапкой SM5-03P-28G-G, 125 В 5 А (каталог ЗИП, T-06262; фото zip_T-06262_microswitch_SM5-03P.png):
            // чёрный корпус ≈20×10×6,4 мм с двумя крепёжными отверстиями, металлическая лапка ≈25 мм, 3 вывода (COM, NO, NC),
            // на COM и NO — фиолетовый и серый провода
            {
                var st = sLock.transform;
                Box(st, "Body", Vector3.zero, new Vector3(0.0198f, 0.0102f, 0.0064f), "PlasticBlack", true, 0.0006f);
                foreach (float hx in new[] { -0.0048f, 0.0048f })
                    Cyl(st, "MountHole", new Vector3(hx, -0.0012f, -0.0033f), new Vector3(0.0026f, 0.0004f, 0.0026f), "Rubber", Quaternion.Euler(90, 0, 0));
                Cyl(st, "Button", new Vector3(-0.003f, 0.0056f, 0), new Vector3(0.0022f, 0.0012f, 0.0022f), "PlasticBlack");
                Box(st, "Lever", new Vector3(0.0035f, 0.0072f, 0), new Vector3(0.025f, 0.0003f, 0.004f), "Zinc", false, 0.0001f)
                    .transform.localRotation = Quaternion.Euler(0, 0, 9f);
                for (int k = 0; k < 3; k++)
                    Box(st, "Terminal" + k, new Vector3(-0.0085f + k * 0.0085f, -0.0078f, 0), new Vector3(0.0008f, 0.0055f, 0.0032f), "Brass", false, 0.0001f);
                MeshObj(st, "WireCOM", AdmMeshKit.Tube("sw_com", new[] { new Vector3(-0.0085f, -0.0105f, 0), new Vector3(-0.0085f, -0.0135f, 0.004f), new Vector3(-0.007f, -0.008f, 0.009f), new Vector3(-0.005f, 0.012f, 0.0105f), new Vector3(-0.004f, 0.035f, 0.0105f) }, 0.0009f), Vector3.zero, Quaternion.identity, "WirePurple", false);
                MeshObj(st, "WireNO", AdmMeshKit.Tube("sw_no", new[] { new Vector3(0f, -0.0105f, 0), new Vector3(0f, -0.0135f, 0.004f), new Vector3(0.0005f, -0.008f, 0.0085f), new Vector3(0.0015f, 0.012f, 0.0085f), new Vector3(0.002f, 0.035f, 0.0085f) }, 0.0009f), Vector3.zero, Quaternion.identity, "WireGrey", false);
            }
            Sensor(sLock, 9, AdmMachine.SafeDoorId, SensorWatch.Locked, "XP4.1-2");

            var sShutter = Node("sens_bag_shutter", _root, new Vector3(0.12f, 0.45f, SafeFront + 0.05f));
            _sensShutter = sShutter;   // стоит на двери (фото v5), геометрия — в BuildDoor
            Sensor(sShutter, 11, "bag_shutter", SensorWatch.Faulty, "XP5.1-2");

            // ---- мешок с рамой (под зоной валидатора, правее центра), висит на направляющих
            var bag = Node("bag", _root, new Vector3(BagX, BagFrameY, BagFrontZ + BagFrameD * BagK / 2f));
            bag.transform.localScale = Vector3.one * BagK;
            bag.GetComponent<AdmComponent>().removedOffset = new Vector3(0, -0.0510f, -0.55f); // выдвигается по направляющим к себе и ставится на пол
            bag.GetComponent<AdmComponent>().dropAtEnd = true;
            BuildBagFrame(bag.transform, "bag_shutter", true);
            {
                // мешок: гладкая чёрная ткань, от рамы до дна; полуширины по высоте — с двух фото. Кант — от середины боков вокруг низа; прозрачный карман
                float top = -BagFrameH / 2f + 0.003f, H = (BagFrameBottom + 0.003f * BagK - 0.0525f) / BagK;
                MeshObj(bag.transform, "Cloth", BagMesh("bag_cloth193", H), new Vector3(0, top, -BagFrameD / 2f), Quaternion.identity, "BagCloth", true);
                Vector3 Seam(float sg, float v, float off) { var q = BagPoint(sg * BagSeam, v, H, -1f); return q + new Vector3(sg * off, 0, -off); }
                var edge = new System.Collections.Generic.List<Vector3>();
                for (int k = 0; k <= 44; k++) edge.Add(Seam(1f, Mathf.Lerp(0.52f, 0.985f, k / 44f), 0.0011f));
                for (int k = 1; k < 40; k++) { var q = BagPoint(BagSeam * (1f - k / 20f), 0.992f, H, -1f); edge.Add(q + new Vector3(0, -0.0010f, -0.0010f)); }
                for (int k = 44; k >= 0; k--) edge.Add(Seam(-1f, Mathf.Lerp(0.52f, 0.985f, k / 44f), 0.0011f));
                MeshObj(bag.transform, "Piping", AdmMeshKit.Tube("bag_pipe137", edge.ToArray(), 0.0019f, 8, 2), new Vector3(0, top, -BagFrameD / 2f), Quaternion.identity, "BagPiping", false);
                foreach (float sg in new[] { -1f, 1f })
                {
                    var up = new List<Vector3>(); for (int k = 0; k <= 24; k++) up.Add(Seam(sg, Mathf.Lerp(0f, 0.42f, k / 24f), 0.0008f));
                    MeshObj(bag.transform, "PipingUpper", AdmMeshKit.Tube(sg < 0 ? "bag_pipe_up137l" : "bag_pipe_up137r", up.ToArray(), 0.0017f, 8, 2), new Vector3(0, top, -BagFrameD / 2f), Quaternion.identity, "BagPiping", false);
                }
                // карман 112×172 мм: окантовка лентой, внутри мятая прозрачная плёнка (v5_safe_bag_box — без описи)
                var pu = BagPoint(0f, 0.405f, H, -1f); var pd = BagPoint(0f, 0.695f, H, -1f);
                var pUp = (pu - pd).normalized; var pF = Vector3.Cross(Vector3.right, pUp).normalized; float lift = 0f; var pc0 = (pu + pd) / 2f;
                for (int k = 0; k <= 10; k++) for (int q = 0; q <= 10; q++) lift = Mathf.Max(lift, -Vector3.Dot(BagPoint(Mathf.Lerp(-0.30f, 0.42f, q / 10f), Mathf.Lerp(0.32f, 0.79f, k / 10f), H, -1f) - pc0, pF));
                var pocket = Group(bag.transform, "LabelPocket");
                pocket.localPosition = new Vector3(-0.0163f, top + pc0.y, -BagFrameD / 2f + pc0.z) - pF * (lift + 0.0008f);
                pocket.localRotation = Quaternion.LookRotation(pF, pUp);
                Decal(pocket, "Film", Vector3.zero, new Vector2(0.0980f, 0.1580f), "T_BagFilm");   // мятая прозрачная плёнка с отражениями
                foreach (float sg in new[] { -1f, 1f })
                {
                    Box(pocket, "WebSide", new Vector3(sg * 0.0520f, 0, -0.0004f), new Vector3(0.0085f, 0.1720f, 0.0022f), "BagWeb", false, 0.0006f);
                    Box(pocket, "WebEnd", new Vector3(0, sg * 0.0818f, -0.0004f), new Vector3(0.1120f, 0.0085f, 0.0022f), "BagWeb", false, 0.0006f);
                }
            }

            BuildDoor();
            BuildDoorConduit();
        }

        /// <summary>Ноутбук инженера: корпус, клавиатура, тачпад; крышка открыта на 110°, на экране — окно MAI
        /// (снимок из «Инструкции по работе с MAI», разд. 1.3). Экран светится сам (эмиссия).</summary>
        static void BuildLaptop(Transform l)
        {
            const float W = 0.33f, D = 0.225f, Hb = 0.017f, Hl = 0.006f;
            Box(l, "Base", new Vector3(0, Hb / 2f, 0), new Vector3(W, Hb, D), "MetalGrey", true, 0.006f);
            Decal(l, "Keyboard", new Vector3(0, Hb + 0.0004f, 0.025f), new Vector2(0.29f, 0.11f), "T_LaptopKeys", Quaternion.Euler(90, 0, 0));
            Box(l, "Touchpad", new Vector3(0, Hb + 0.0002f, -0.065f), new Vector3(0.105f, 0.0006f, 0.065f), "PlasticDark", false, 0.003f);
            Box(l, "Feet", new Vector3(0, 0.0005f, 0), new Vector3(W - 0.04f, 0.001f, D - 0.04f), "Rubber", false);
            // порт USB-A на правом боку: сюда входит кабель к АДМ (MaiCables.LapPort)
            Box(l, "UsbRim", new Vector3(W / 2f, 0.0090f, -0.030f), new Vector3(0.0006f, 0.0066f, 0.0146f), "Zinc", false, 0f);
            Box(l, "UsbHole", new Vector3(W / 2f + 0.0001f, 0.0090f, -0.030f), new Vector3(0.0006f, 0.0052f, 0.0130f), "Void", false, 0f);
            Box(l, "UsbTongue", new Vector3(W / 2f + 0.0002f, 0.0101f, -0.030f), new Vector3(0.0006f, 0.0014f, 0.0108f), "PlasticBlack", false, 0f);
            var lid = Group(l, "Lid");
            lid.localPosition = new Vector3(0, Hb, D / 2f);
            lid.localRotation = Quaternion.Euler(110f, 0, 0); // открыт на 110°
            Box(lid, "Shell", new Vector3(0, Hl / 2f, -D / 2f), new Vector3(W, Hl, D), "MetalGrey", true, 0.005f);
            Box(lid, "Bezel", new Vector3(0, -0.0002f, -D / 2f), new Vector3(W - 0.004f, 0.0006f, D - 0.004f), "PcbBlack", false, 0.004f);
            var scr = Decal(lid, "Screen", new Vector3(0, -0.0007f, -D / 2f - 0.004f), new Vector2(0.304f, 0.171f), "T_LaptopScreen", Quaternion.Euler(-90, 0, 0));
            var sm = new Material(TexMat("T_LaptopScreen", false, 0.6f)) { name = "M_LaptopScreen" };
            sm.EnableKeyword("_EMISSION");
            sm.SetTexture("_EmissionMap", Tex("T_LaptopScreen"));
            sm.SetColor("_EmissionColor", new Color(0.85f, 0.85f, 0.85f));
            sm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            var smPath = $"{MatDir}/M_LaptopScreen.mat";
            AssetDatabase.DeleteAsset(smPath); AssetDatabase.CreateAsset(sm, smPath);
            scr.GetComponent<Renderer>().sharedMaterial = sm;
            Cyl(l, "HingeL", new Vector3(-W / 2f + 0.05f, Hb, D / 2f - 0.004f), new Vector3(0.007f, 0.03f, 0.007f), "PlasticDark", Quaternion.Euler(0, 0, 90));
            Cyl(l, "HingeR", new Vector3(W / 2f - 0.05f, Hb, D / 2f - 0.004f), new Vector3(0.007f, 0.03f, 0.007f), "PlasticDark", Quaternion.Euler(0, 0, 90));
        }

        /// <summary>ИБП по фото ups_photo.jpg и v5_drawers_open_ups_psu.jpg: чёрная стальная коробка, П-образная крышка
        /// с винтами на боковинах; сверху квадратное поле сквозной перфорации (через отверстия видно батарею и плату),
        /// у торца к БП — кнопка, три светодиода, шильдик и оранжевая наклейка «При демонтаже выключить ИБП»;
        /// на боковине — малое поле перфорации и наклейка с QR-кодом.</summary>
        const float UpsTermX0 = 0.0188f, UpsTermStep = 0.01045f, UpsTermDrop = 0.0751f;   // по фото 1, фото 2 и видео 4,5 с вместе
        static void BuildUps(Transform u, float W, float H, float L)
        {
            // невидимый коллайдер на весь корпус (клик по ИБП)
            Box(u, "Case", Vector3.zero, new Vector3(W, H, L), "UpsSide", true).GetComponent<Renderer>().enabled = false;
            const float T = 0.0012f, CDb = 0.0133f;
            Box(u, "Bottom", new Vector3(0, -H / 2f + T / 2f, -CDb / 2f), new Vector3(W, T, L - CDb), "UpsSide", false);
            Box(u, "Wall_Front", new Vector3(0, 0, -L / 2f + T / 2f), new Vector3(W, H, T), "UpsSide", false, 0.0008f);
            // задний левый угол корпуса вырезан (фото сверху 21.12): 59×11 мм; внизу выреза, ≈57 мм ниже крышки, — клеммник 220 В
            const float CW = 0.0636f, CD = 0.0133f;   // вырез насквозь: между зажимами виден настил (фото 2 крупно)
            float cxr = -W / 2f + CW, czf = L / 2f - CD, cyb = -H / 2f;
            Box(u, "Wall_Rear", new Vector3((cxr + W / 2f) / 2f, 0, L / 2f - T / 2f), new Vector3(W - CW, H, T), "UpsSide", false, 0.0005f);
            Box(u, "NotchBack", new Vector3(-W / 2f + CW / 2f, (cyb + H / 2f) / 2f, czf - T / 2f), new Vector3(CW, H, T), "UpsSide", false, 0.0005f);
            Box(u, "NotchSide", new Vector3(cxr + T / 2f, (cyb + H / 2f) / 2f, L / 2f - CD / 2f), new Vector3(T, H, CD), "UpsSide", false, 0.0005f);
            Box(u, "Wall_L", new Vector3(-W / 2f + T / 2f, 0, -CD / 2f), new Vector3(T, H, L - CD), "UpsSide", false);
            Box(u, "Wall_R", new Vector3(W / 2f - T / 2f, 0, 0), new Vector3(T, H, L), "UpsSide", false);
            // крышка: верх — сквозная перфорация (поле ближе к лицевой панели), борта крышки чуть выступают, по 2 винта
            Decal(u, "LidTop", new Vector3(0, H / 2f + 0.0004f, 0), new Vector2(W + 0.002f, L), "T_UpsTop", Quaternion.Euler(90, 180, 0), true);
            Box(u, "LidCutEdge", new Vector3((cxr - W / 2f) / 2f - 0.0008f, H / 2f - 0.0002f, czf + 0.0003f), new Vector3(CW + 0.0016f, 0.0016f, 0.0015f), "PlasticBlack", false, 0f);   // чёрная кромка крышки вдоль выреза под клеммник (фото 2 и видео 2 с)
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(u, "LidFlange", new Vector3(sx * (W / 2f + 0.0006f), H / 2f - 0.024f, sx < 0 ? -CD / 2f : 0f), new Vector3(0.0012f, 0.048f, sx < 0 ? L - CD : L), "UpsSide", false, 0.0004f);
                foreach (float sz in new[] { -L / 2f + 0.012f, L / 2f - (sx < 0 ? 0.022f : 0.012f) })
                    Cyl(u, "LidScrew", new Vector3(sx * (W / 2f + 0.0014f), H / 2f - 0.042f, sz), new Vector3(0.006f, 0.0012f, 0.006f), "Zinc", Quaternion.Euler(0, 0, 90));
            }
            // внутри (видно сквозь отверстия): тёмное дно, аккумулятор, плата с трансформатором и конденсаторами
            Box(u, "InnerFloor", new Vector3(0, -H / 2f + 0.0016f, -CDb / 2f), new Vector3(W - 0.004f, 0.0006f, L - CDb - 0.004f), "Void", false);
            float bl = Mathf.Min(0.15f, L - 0.034f), pl = Mathf.Min(0.15f, L - 0.024f);
            float bw = Mathf.Min(0.095f, W * 0.48f), bx = -W / 2f + 0.004f + bw / 2f, pw = W - bw - 0.012f, px = W / 2f - 0.004f - pw / 2f;
            Box(u, "Battery", new Vector3(bx, -H / 2f + 0.002f + (H - 0.026f) / 2f, -0.012f), new Vector3(bw, H - 0.026f, bl), "Void", false, 0f);
            // сквозь отверстия (фото 2 крупно): серые стенки батареи справа, белые и красный провода наискосок, жёлтая обмотка слева, остальное тёмное
            Decal(u, "Inside", new Vector3(0, H / 2f - 0.0095f, -L / 2f + 0.0555f), new Vector2(0.1340f, 0.1090f), "T_UpsInside", Quaternion.Euler(90, 180, 0));
            // фото 22.12: сквозь перфорацию ИБП внутри темно (лишь редкие красные блики) — плата и трансформатор тёмные
            Box(u, "Pcb", new Vector3(px, -H / 2f + 0.012f, -0.005f), new Vector3(pw, 0.0016f, pl), "Void", false, 0f);
            Box(u, "Transformer", new Vector3(px, -H / 2f + 0.030f, -0.04f), new Vector3(Mathf.Min(0.045f, pw - 0.006f), 0.034f, 0.04f), "Void", false, 0f);
            for (int k = 0; k < 3; k++)
                Cyl(u, "Cap" + k, new Vector3(px - pw / 2f + 0.011f + k * (pw - 0.022f) / 2f, -H / 2f + 0.028f, 0.035f), new Vector3(0.016f, 0.015f, 0.016f), "PlasticDark");
            // у торца к БП (фото 22.12, крупно; расстояния от левого края и от торца): оранжевая наклейка «При демонтаже
            // отключить ИБП» поперёк (17/40 мм), чёрная круглая кнопка (37/30), светодиоды зелёный, жёлтый, красный (47, 55, 62/30),
            // над ними значки (18 мм от торца), белый шильдик справа (71–129 мм, 12–42 мм от торца) — читается со стороны БП
            float top = H / 2f + 0.0008f, zr = L / 2f;   // отсчёт приборов — от заднего торца крышки (фото 2 крупно)
            Decal(u, "WarnSticker", new Vector3(-W / 2f + 0.0159f, top, zr - 0.0463f), new Vector2(0.0206f, 0.0518f), "T_UpsWarn", Quaternion.Euler(90, 1.6f, 0), true);
            Cyl(u, "PowerButtonRing", new Vector3(-W / 2f + 0.0391f, top - 0.0004f, zr - 0.0347f), new Vector3(0.0118f, 0.0006f, 0.0122f), "PcbBlack");
            MeshObj(u, "PowerButton", AdmMeshKit.Lathe("ups_button141", new[] { new Vector2(0.0054f, 0.0008f), new Vector2(0.0053f, 0f), new Vector2(0.0046f, -0.0011f), new Vector2(0.0034f, -0.0020f), new Vector2(0.0018f, -0.00255f), new Vector2(0.00001f, -0.0027f) }, 36), new Vector3(-W / 2f + 0.0391f, top, zr - 0.0347f), Quaternion.Euler(90, 0, 0), "UpsButton", false);
            string[] led = { "LedGreen", "LedAmber", "LedRedOff" };
            float[] ledX = { 0.0509f, 0.0593f, 0.0675f };
            for (int k = 0; k < 3; k++)
            {
                Cyl(u, "LedRim" + k, new Vector3(-W / 2f + ledX[k], top - 0.0002f, zr - 0.0347f), new Vector3(0.0042f, 0.0006f, 0.0044f), "PlasticBlack");
                Cyl(u, "Led" + k, new Vector3(-W / 2f + ledX[k], top + 0.0002f, zr - 0.0347f), new Vector3(0.0034f, 0.0008f, 0.0036f), led[k]);
            }
            Decal(u, "Icons", new Vector3(-W / 2f + 0.0541f, top, zr - 0.0209f), new Vector2(0.0410f, 0.0073f), "T_UpsIcons", Quaternion.Euler(90, 0, 0), true);
            Decal(u, "UpsLabel", new Vector3(-W / 2f + 0.1110f, top, zr - 0.0301f), new Vector2(0.0664f, 0.0376f), "T_UpsLabel", Quaternion.Euler(90, 180, 0), true);
            // клеммник 220 В: пять серых зажимов в ряд на дне выреза, шаг 7,7 мм, винты сверху (фото сверху 21.12)
            for (int k = 0; k < 5; k++)
            {
                float tx = -W / 2f + UpsTermX0 + k * UpsTermStep;
                // серая колодка: ячейки сросшиеся, между ними сверху прорези; ближе к стенке — отверстия: крайние с винтами, средние пустые (фото 1 крупно)
                Box(u, "AcClamp" + k, new Vector3(tx, H / 2f - UpsTermDrop - 0.006f, L / 2f - 0.0066f), new Vector3(0.0088f, 0.012f, 0.0100f), "TermGrey", false, 0.0008f);
                Cyl(u, "AcClampPit", new Vector3(tx, H / 2f - UpsTermDrop + 0.0001f, L / 2f - 0.0068f), new Vector3(0.0060f, 0.0004f, 0.0062f), "PlasticSlate");
                Cyl(u, "AcClampScrew", new Vector3(tx, H / 2f - UpsTermDrop + 0.0002f, L / 2f - 0.0068f), new Vector3(0.0047f, 0.0006f, 0.0049f), "Zinc");
                if (k == 4) continue;
                Box(u, "AcClampWeb", new Vector3(tx + UpsTermStep / 2f, H / 2f - UpsTermDrop - 0.0075f, L / 2f - 0.0072f), new Vector3(0.0022f, 0.009f, 0.0100f), "TermGrey", false, 0f);
                Cyl(u, "AcClampHole", new Vector3(tx + UpsTermStep / 2f, H / 2f - UpsTermDrop - 0.0029f, L / 2f - 0.0106f), new Vector3(0.0030f, 0.0004f, 0.0030f), k == 0 || k == 3 ? "Zinc" : "Void");
            }
            // на задней стенке тонкая белая рамка вокруг разъёма (фото 1 крупно)
            Decal(u, "RearFrame", new Vector3(-W / 2f + 0.1056f, H / 2f - 0.0175f, L / 2f + 0.0003f), new Vector2(0.0420f, 0.0130f), "T_UpsRear", Quaternion.Euler(0, 180, 0), true);
            // белый разъём на задней стенке справа от выреза: 87 мм от левого края, ≈17 мм ниже крышки
            Box(u, "CommPlug", new Vector3(-W / 2f + 0.0972f, H / 2f - 0.0175f, L / 2f + 0.0025f), new Vector3(0.0120f, 0.006f, 0.006f), "White", false, 0.0005f);
            // боковина (к ящику валидатора): малое поле перфорации у торца и наклейка с QR
            Decal(u, "SidePerf", new Vector3(W / 2f + 0.0013f, -H / 2f + 0.031f, 0), new Vector2(L, 0.062f), "T_UpsSide", Quaternion.Euler(0, -90, 0)); // ниже бортов крышки
            Decal(u, "QrSticker", new Vector3(W / 2f + 0.0016f, -0.018f, -L / 2f + 0.06f), new Vector2(0.022f, 0.026f), "T_QrSticker", Quaternion.Euler(0, -90, 0));
        }

        /// <summary>Блок питания T-120D (фото v5_drawers_open_ups_psu.jpg): оцинкованный кожух со сквозной перфорацией
        /// сверху и по бокам (внутри видна плата, конденсаторы, трансформатор, радиатор), сплошной участок у торца с
        /// клеммником на винтах и красными наконечниками проводов, планка маркировки клемм, жёлтая наклейка у дальнего торца.</summary>
        const float PsuTermX0 = -0.0317f, PsuTermStep = 0.0079f;
        static void BuildPsu(Transform p)
        {
            const float L = 0.199f, W = 0.098f, H = 0.038f, T = 0.0008f;
            Box(p, "Case", Vector3.zero, new Vector3(W, H, L), "Mesh", true).GetComponent<Renderer>().enabled = false;
            Box(p, "Base", new Vector3(0, -H / 2f + T / 2f, 0), new Vector3(W, T, L), "Mesh", false);
            Box(p, "End_Rear", new Vector3(0, 0, L / 2f - T / 2f), new Vector3(W, H, T), "Mesh", false);
            Decal(p, "Top", new Vector3(0, H / 2f, 0), new Vector2(L, W), "T_PsuTop", Quaternion.Euler(90, -90, 0), true);
            Decal(p, "Side_R", new Vector3(W / 2f + 0.0001f, 0, 0), new Vector2(L, H), "T_PsuPlate", Quaternion.Euler(0, -90, 0));   // справа — сплошная стенка основания с табличкой (каталог T-06175, v5_top_zones_full_out крупно)
            Decal(p, "Side_L", new Vector3(-W / 2f, 0, 0), new Vector2(L, H), "T_PsuSideB", Quaternion.Euler(0, 90, 0), true);
            // внутренности
            // сквозь перфорацию (фото 2 крупно): кремовая плата с деталями — чёрные и жёлтые конденсаторы, электролиты с серебристым верхом;
            // лимонный трансформатор стоит выше, отдельной деталью
            Decal(p, "Inside", new Vector3(0, H / 2f - 0.0125f, 0.0100f), new Vector2(0.0970f, 0.1780f), "T_PsuInside", Quaternion.Euler(90, 0, 0));
            Box(p, "Transformer", new Vector3(-0.0001f, H / 2f - 0.0150f, 0.0236f), new Vector3(0.0240f, 0.0200f, 0.0192f), "TapeLime", false, 0.0020f);
            // Передок (каталог ЗИП T-06175; v5: фото 21.12 и видео 22.12): крышка кончается за 20 мм до края основания и загнута вниз на 13 мм,
            // слева у неё лапка с винтом, справа до самого края идёт стенка основания. В открытой нише — плата, на ней чёрный клеммник на 9 мест
            // (шаг 7,9 мм) с рёбрами, винты под прозрачной янтарной шторкой; из-под неё вперёд выходят наконечники в красной изоляции.
            float zf = -L / 2f, zc = zf + 0.020f, yb = -H / 2f, yT = yb + 0.0053f;
            Box(p, "CoverLip", new Vector3(0.0040f, H / 2f - 0.0065f, zc), new Vector3(0.0890f, 0.013f, T), "Mesh", false, 0f);
            Box(p, "CoverFootFace", new Vector3(-0.04475f, 0, zc), new Vector3(0.0085f, H, T), "Mesh", false, 0f);
            Box(p, "CoverFoot", new Vector3(-0.04475f, yb + 0.0060f, zc - 0.0078f), new Vector3(0.0085f, 0.0010f, 0.0156f), "Mesh", false, 0.0003f);
            Cyl(p, "FootScrew", new Vector3(-0.0444f, yb + 0.0074f, zc - 0.0105f), new Vector3(0.0058f, 0.0018f, 0.0058f), "Zinc");
            Box(p, "ChassisWallR", new Vector3(W / 2f - 0.0006f, 0, zf + 0.0105f), new Vector3(0.0010f, H, 0.0210f), "Mesh", false, 0f);
            Box(p, "PcbFront", new Vector3(0.0030f, yb + 0.0044f, zf + 0.0170f), new Vector3(0.0860f, 0.0016f, 0.0300f), "PcbTan", false, 0.0002f);
            Box(p, "TermBase", new Vector3(-0.0001f, yT + 0.0032f, zf + 0.00925f), new Vector3(0.0724f, 0.0064f, 0.0125f), "PlasticBlack", false, 0.0003f);
            var rib = AdmMeshKit.Prism("psu_term_rib118", new[] { new Vector2(0.0030f, 0f), new Vector2(0.0155f, 0f), new Vector2(0.0155f, 0.0140f), new Vector2(0.0040f, 0.0140f), new Vector2(0.0030f, 0.0128f) }, 0.0012f, 0.0002f);
            var sleeve = AdmMeshKit.Lathe("psu_lug_sleeve118", new[] { new Vector2(0.0006f, 0.0145f), new Vector2(0.0025f, 0.0145f), new Vector2(0.00285f, 0.0140f), new Vector2(0.00285f, 0.0100f), new Vector2(0.0024f, 0.0086f), new Vector2(0.0024f, 0.0074f),
                new Vector2(0.0028f, 0.0060f), new Vector2(0.0028f, 0.0006f), new Vector2(0.0024f, 0f), new Vector2(0.0011f, 0.0003f) }, 20);
            for (int k = 0; k <= 9; k++)
                MeshObj(p, "TermRib", rib, new Vector3(-0.03565f + k * 0.0079f, yT, zf), Quaternion.identity, "PlasticBlack", false);
            // L N ⏚ +12V COM COM +24V COM +5V; наконечники на всех местах, кроме третьего COM
            for (int k = 0; k < 9; k++)
            {
                float x = PsuTermX0 + k * PsuTermStep;
                Box(p, "TermPlate", new Vector3(x, yT + 0.0068f, zf + 0.0090f), new Vector3(0.0060f, 0.0008f, 0.0085f), "Zinc", false, 0.0002f);
                Cyl(p, "TermScrew", new Vector3(x, yT + 0.0088f, zf + 0.0098f), new Vector3(0.0054f, 0.0020f, 0.0054f), "Zinc");
                if (k == 7) continue;
                Box(p, "LugTongue", new Vector3(x, yT + 0.0076f, zf + 0.0062f), new Vector3(0.0050f, 0.0008f, 0.0070f), "Zinc", false, 0.0002f);
                MeshObj(p, "LugSleeve", sleeve, new Vector3(x, yT + 0.0078f, zf - 0.0110f), Quaternion.identity, "LugRed", false).transform.localScale = new Vector3(1f, 0.82f, 1f);
                // провода от наконечников — гибкие (FlexConduit), строятся в сервисной зоне: при откидывании БП тянутся за ним
            }
            Box(p, "TermFlap", new Vector3(-0.0001f, yT + 0.0146f, zf + 0.0093f), new Vector3(0.0730f, 0.0009f, 0.0132f), "AmberClear", false, 0f);
            Box(p, "TermFlapFront", new Vector3(-0.0001f, yT + 0.0136f, zf + 0.0026f), new Vector3(0.0730f, 0.0029f, 0.0007f), "AmberEdge", false, 0f);
            Box(p, "TermFlapRear", new Vector3(-0.0001f, yT + 0.0150f, zf + 0.0160f), new Vector3(0.0730f, 0.0016f, 0.0008f), "AmberEdge", false, 0f);
            // маркировка — наклейка 77×9 мм на самой крышке у её передней кромки
            Decal(p, "TermMarks", new Vector3(0.0004f, H / 2f + 0.0004f, zc + 0.0041f), new Vector2(0.077f, 0.0093f), "T_PsuTerm", Quaternion.Euler(90, 0, 0));
            // справа от клеммника на плате: зелёный светодиод у крышки и подстроечник +5V перед ним
            Cyl(p, "PowerLed", new Vector3(0.0415f, yT + 0.0040f, zc - 0.0005f), new Vector3(0.0030f, 0.0080f, 0.0030f), "LedGreen");
            Cyl(p, "VAdj", new Vector3(0.0415f, yT + 0.0045f, zf + 0.0122f), new Vector3(0.0058f, 0.0090f, 0.0058f), "Capron");
            // наклейки: жёлтая предупреждающая — сверху у дальнего торца; шильдик T-120D — на боковине
            // жёлтая CAUTION — справа у заднего торца, читается спереди; за ней поперёк торца чёрная планка-прижим (фото 22.12)
            Decal(p, "WarnSticker", new Vector3(0.0258f, H / 2f + 0.0004f, L / 2f - 0.0126f), new Vector2(0.0408f, 0.0186f), "T_PsuWarn", Quaternion.Euler(90, 0, 0));   // верхнюю строку закрывает планка
            // маленькая жёлтая наклейка у клеммного торца справа, на перфорации сразу за планкой маркировки (≈19×10 мм)
            Decal(p, "InputSticker", new Vector3(0.0400f, H / 2f + 0.0004f, -L / 2f + 0.0373f), new Vector2(0.0188f, 0.0105f), "T_PsuInput", Quaternion.Euler(90, 0, 0));
            {   // планка 91×10 мм: передние углы скруглены R4,5 (фото 1 и 2, видео 6,5 с)
                var rc = new List<Vector2> { new Vector2(0.0455f, 0.00525f), new Vector2(-0.0455f, 0.00525f) };
                for (int k = 0; k <= 5; k++) { float a = (180f + 18f * k) * Mathf.Deg2Rad; rc.Add(new Vector2(-0.0410f + 0.0045f * Mathf.Cos(a), -0.00075f + 0.0045f * Mathf.Sin(a))); }
                for (int k = 0; k <= 5; k++) { float a = (270f + 18f * k) * Mathf.Deg2Rad; rc.Add(new Vector2(0.0410f + 0.0045f * Mathf.Cos(a), -0.00075f + 0.0045f * Mathf.Sin(a))); }
                MeshObj(p, "RearClamp", AdmMeshKit.Plate("psu_clamp158", rc.ToArray(), 0.007f, 'y'), new Vector3(-0.003f, H / 2f + 0.003f, L / 2f - 0.002f), Quaternion.identity, "HammerMid", false);
            }   // 91×10 мм (фото 21.12, 12:22)
            Decal(p, "Label", new Vector3(W / 2f + 0.0004f, -0.002f, 0.03f), new Vector2(0.076f, 0.03f), "T_PsuLabel", Quaternion.Euler(0, -90, 0));
        }

        // Рама мешка (фото bag_installed_spare_left.jpg): серая стальная скоба с отгибами по бокам и вырезом-ручкой спереди,
        // под ней чёрный пластиковый короб с окном; в окне — зелёный затвор с зубцами, красная планка с тремя винтами,
        // красный фиксатор справа с кольцом, пломба-стяжка; внизу окна — гребёнка
        // размеры — по safe_open_bag и bag_installed_spare_left вместе: рама 240×118 мм, низ на 391 мм от пола, лицо в 104 мм за плоскостью рамки сейфа
        // рама мешка: внутренние размеры узла — в масштабе снятия (240 мм), настоящая ширина 210 мм → BagK. Масштаб и глубина решены по трём фото
        // сейфа вместе (safe_open_bag, bag_installed_spare_left, safe_open_no_bag) и проверены запасной рамой, стоящей на полу
        const float FloorY = 0.0390f, BagX = 0.0783f, BagFrameW = 0.240f, BagFrameH = 0.118f, BagFrameD = 0.2f, BagRailHalf = 0.1164f, BagK = 0.875f, BagFrontZ = -0.1600f, BagFrameBottom = 0.4035f;
        static float BagFrameY => BagFrameBottom + BagFrameH * BagK / 2f;

        /// <summary>Плита одним куском с овальными пазами 8×11,7 мм (мм, верх на y = 0): вокруг пазов фаска 0,25 мм, по краю боковины вниз. recess — само заглубление паза: стенки 2,4 мм,
        /// дно и сквозная прорезь 4,8×8,2.</summary>
        static Mesh OvalPlate(string key, float x0, float x1, float z0, float z1, float[] cxs, float[] czs, float hx, float hz, bool recess)
        {
            const int N = 48; var v = new List<float>(); var n = new List<float>(); var t = new List<int>();
            Vector3 Oval(int k, float r, float half, float y) { float a = (k + 0.5f) / N * Mathf.PI * 2f, c = Mathf.Cos(a), q = Mathf.Sin(a); return new Vector3(c * r, y, q * r + (q > 0f ? half : -half)); }
            Vector3 Dir(int k, float s2, float y) { float a = (k + 0.5f) / N * Mathf.PI * 2f; return new Vector3(s2 * Mathf.Cos(a), y, s2 * Mathf.Sin(a)).normalized; }
            int Ad(Vector3 p, Vector3 m) { v.AddRange(new[] { p.x, p.y, p.z }); n.AddRange(new[] { m.x, m.y, m.z }); return v.Count / 3 - 1; }
            void Tr(Vector3 a, Vector3 b, Vector3 c, Vector3 m) { t.AddRange(new[] { Ad(a, m), Ad(b, m), Ad(c, m) }); }
            void Ring(Vector3 o, float ra, float ha, float ya, float rb, float hb, float yb, System.Func<int, Vector3> m)
            {
                int b = v.Count / 3;
                for (int k = 0; k <= N; k++) { Ad(o + Oval(k, ra, ha, ya), m(k)); Ad(o + Oval(k, rb, hb, yb), m(k)); }
                for (int k = 0; k < N; k++) { int i = b + 2 * k; t.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 }); }
            }
            if (recess)
            {
                Ring(Vector3.zero, 4.00f, 1.85f, -0.25f, 3.85f, 1.85f, -2.4f, k => Dir(k, -1f, 0.2f));
                Ring(Vector3.zero, 3.85f, 1.85f, -2.4f, 2.4f, 1.7f, -2.4f, k => Vector3.up);
                Ring(Vector3.zero, 2.4f, 1.7f, -2.4f, 2.4f, 1.7f, -4.2f, k => Dir(k, -1f, 0.2f));
                Tr(new Vector3(-2.6f, -4.2f, -4.3f), new Vector3(2.6f, -4.2f, -4.3f), new Vector3(2.6f, -4.2f, 4.3f), Vector3.up); Tr(new Vector3(-2.6f, -4.2f, -4.3f), new Vector3(2.6f, -4.2f, 4.3f), new Vector3(-2.6f, -4.2f, 4.3f), Vector3.up);
                return AdmMeshKit.Data(key, v.ToArray(), n.ToArray(), t.ToArray());
            }
            var xs = new List<float> { x0 }; foreach (float c in cxs) { xs.Add(c - hx); xs.Add(c + hx); } xs.Add(x1);
            var zs = new List<float> { z0 }; foreach (float c in czs) { zs.Add(c - hz); zs.Add(c + hz); } zs.Add(z1);
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < zs.Count; j++)
                {
                    Vector3 a = new Vector3(xs[i], 0, zs[j]), b = new Vector3(xs[i + 1], 0, zs[j]), c = new Vector3(xs[i + 1], 0, zs[j + 1]), d = new Vector3(xs[i], 0, zs[j + 1]);
                    if (i % 2 == 0 || j % 2 == 0) { Tr(a, b, c, Vector3.up); Tr(a, c, d, Vector3.up); continue; }
                    // паз: между его кромкой и четырьмя углами клетки, без вершин на рёбрах клетки — стык с соседями не виден
                    var o = (a + c) / 2f; var cr = new[] { c, d, a, b };   // углы по четвертям: +x+z, −x+z, −x−z, +x−z
                    int Qu(int k) => (k % N) * 4 / N;
                    for (int k = 0; k < N; k++) { var p = o + Oval(k, 4.25f, 1.85f, 0); var q = o + Oval(k + 1, 4.25f, 1.85f, 0); Tr(cr[Qu(k)], p, q, Vector3.up); if (Qu(k) != Qu(k + 1)) Tr(cr[Qu(k)], cr[Qu(k + 1)], q, Vector3.up); }
                    Ring(o, 4.25f, 1.85f, 0f, 4.00f, 1.85f, -0.25f, k => Dir(k, -0.7f, 0.7f));
                }
            void Side(Vector3 a, Vector3 b, Vector3 m) { var dn = Vector3.down * 4.4f; Tr(a, b, b + dn, m); Tr(a, b + dn, a + dn, m); }
            Vector3 A = new Vector3(x0, 0, z0), B = new Vector3(x1, 0, z0), C = new Vector3(x1, 0, z1), D = new Vector3(x0, 0, z1);
            Side(A, B, Vector3.back); Side(B, C, Vector3.right); Side(C, D, Vector3.forward); Side(D, A, Vector3.left);
            return AdmMeshKit.Data(key, v.ToArray(), n.ToArray(), t.ToArray());
        }

        static Mesh BagButton() => AdmMeshKit.Lathe("bag_button193", new[] { new Vector2(0.0052f, 0f), new Vector2(0.0052f, -0.0006f), new Vector2(0.0047f, -0.0017f), new Vector2(0.0036f, -0.0026f), new Vector2(0.0024f, -0.0030f), new Vector2(0.0019f, -0.0030f), new Vector2(0.0018f, -0.0012f), new Vector2(0.0001f, -0.0012f) }, 24);

        /// <summary>Номерная пломба MONIRON (фото заказчика 26.12): корпус замка и флажок 21×54 мм с наклейкой. Начало — замок, флажок вниз.</summary>
        static Transform SealTag(Transform p, string name, Vector3 pos, Quaternion rot, string tex)
        {
            var g = Group(p, name); g.localPosition = pos; g.localRotation = rot;
            Box(g, "SealLock", Vector3.zero, new Vector3(0.0150f, 0.0150f, 0.0046f), "SealRed", false, 0.0010f); Box(g, "SealNeck", new Vector3(0, -0.0085f, 0), new Vector3(0.0180f, 0.0050f, 0.0022f), "SealRed", false, 0.0006f);
            Box(g, "SealFlag", new Vector3(0, -0.0365f, 0), new Vector3(0.0210f, 0.0540f, 0.0014f), "SealRed", false, 0.0005f);
            Decal(g, "SealPrint", new Vector3(0, -0.0365f, -0.00078f), new Vector2(0.0536f, 0.0206f), tex, Quaternion.Euler(0, 0, -90f));
            return g;
        }

        /// <summary>Пломба на штырьке створки: k — длина петли (у уложенного мешка короче, чтобы флажок не лёг в пол), yaw — поворот флажка вокруг своей длины.</summary>
        static void BuildSeal(Transform sh, Func<float, float, float, Vector3> P, float k, float yaw, string tex)
        {
            Vector3 L(float x, float y, float z) => P(x, 106.6f - (106.6f - y) * k, z);
            string id = k < 1f ? "s" : "";
            Cyl(sh, "SealPin", P(0, 103.2f, 1.5f), new Vector3(0.0067f, 0.0080f, 0.0067f), "Chrome", Quaternion.Euler(90, 0, 0));
            MeshObj(sh, "SealLoop", AdmMeshKit.Tube("bag_seal120" + id, new[] { L(-6f, 38f, -1.2f), L(-11f, 42f, -1.5f), L(-14.3f, 62f, -1.5f), L(-13f, 88f, -1f), L(-6f, 102f, 0f), P(0, 106.6f, 0f), L(6f, 100f, 0f), L(8.6f, 86f, -1f), L(4f, 58f, -2f), L(-1f, 40f, -2.6f), L(-3f, 32f, -2.8f) }, 0.0014f, 8, 6), Vector3.zero, Quaternion.identity, "SealRed", false);
            SealTag(sh, "SealTag", L(-6f, 31f, 0f) + new Vector3(0, 0, -0.0110f), Quaternion.Euler(0, 0, -14.5f) * Quaternion.Euler(0, yaw, 0), tex);
            MeshObj(sh, "SealTail", AdmMeshKit.Tube("bag_seal_tail120" + id, new[] { L(-3f, 32f, -3f), L(4f, 20f, -4f), L(13f, -2f, -4.5f), L(24.5f, -30f, -5f) }, 0.0012f, 8, 6), Vector3.zero, Quaternion.identity, "SealRed", false);
        }

        static void BuildBagFrame(Transform t, string shutterId, bool bracket)
        {
            // Лицо — по safe_open_bag и bag_installed_spare_left (все детали симметричны и сошлись до 1 мм), верх — по bag_top_open.
            // P(x, y, z) в мм: x — от середины, y — от низа рамы, z — от лица вглубь.
            float W = BagFrameW, H = BagFrameH, zf = -BagFrameD / 2f;
            const float TopL = 350f, HoleX = 70f, GreenEnd = 164f, HoleEnd = 258f + 15f;   // длина и штырьки — по safe_open_bag (штырёк на 308 мм) и bag_top_open
            Vector3 P(float px, float py, float pz) => new Vector3(px * 0.001f, py * 0.001f - H / 2f, zf + pz * 0.001f);
            GameObject Bx(Transform pr, string n, float xa, float xb, float ya, float yb, float za, float zb, string m, float r = 0.0008f, bool col = false) =>
                Box(pr, n, P((xa + xb) / 2f, (ya + yb) / 2f, (za + zb) / 2f), new Vector3(xb - xa, yb - ya, zb - za) * 0.001f, m, col, r);
            var bodyCol = new GameObject("FrameBodyCollider"); bodyCol.transform.SetParent(t, false);
            var bc = bodyCol.AddComponent<BoxCollider>(); bc.center = P(0, 59, 197); bc.size = new Vector3(W, H, 0.305f);
            var bar = AdmMeshKit.Prism("bag_front_bar193", new[] { new Vector2(0.0070f, 0f), new Vector2(0.0450f, 0f), new Vector2(0.0450f, 0.0235f), new Vector2(0.0180f, 0.0243f), new Vector2(0.0012f, 0.0202f), new Vector2(0f, 0.0190f), new Vector2(0f, 0.0080f) }, W, 0.0008f);
            MeshObj(t, "FrontBar", bar, P(0, 0, 0), Quaternion.identity, "BagPlastic", false);
            foreach (float s in new[] { -1f, 1f })
            {
                float o = s * 120f, i = s * 80.5f; float xa = Mathf.Min(o, i), xb = Mathf.Max(o, i);
                // нижняя часть стойки сбоку открыта: между лицом и задней стенкой четыре ячейки (safe_open_bag, запасная рама)
                float xi = s * 100f, xl0 = Mathf.Min(i, xi), xl1 = Mathf.Max(i, xi), xc0 = Mathf.Min(o, xi), xc1 = Mathf.Max(o, xi);
                Bx(t, "PostLower", xl0, xl1, 20f, 78.1f, 1.5f, 9f, "BagPlastic", 0f);   // изнутри стойка тонкая: на двух фото красная планка и её крайний винт видны у самой кромки окна
                Bx(t, "PostLowerFace", xa, xb, 20f, 78.4f, 0f, 3f, "BagPlastic", 0.0006f);
                Bx(t, "PostLowerBack", xc0, xc1, 0f, 78.1f, 37f, 45f, "BagPlastic", 0f);
                foreach (var (ra, rb) in new[] { (31f, 34f), (50f, 53f), (62f, 65f), (76f, 78.1f) }) Bx(t, "PostRib", xc0, xc1, ra, rb, 2f, 38f, "BagPlastic", 0f);
                Bx(t, "PostUpper", xa, xb, 78.9f, 118f, -0.6f, 9f, "BagPlastic", 0.0010f);
                Bx(t, "PostUpperSide", xc0, xc1, 78.9f, 118f, 8.4f, 45f, "BagPlastic", 0f);
                Bx(t, "PostUpperTop", xl0, xl1, 110f, 118f, 8.4f, 45f, "BagPlastic", 0f);
                // окно глубокое: от лица до красной планки 70 мм, стенки проёма в тени — почти чёрные (safe_open_bag, bag_installed_spare_left, v5_safe_bag_box вместе)
                Bx(t, "WindowShade", Mathf.Min(xi, s * 99.2f), Mathf.Max(xi, s * 99.2f), 20.5f, 110f, 9f, 72f, "BagShade", 0f);
                Bx(t, "WindowEdge", Mathf.Min(i, s * 80.2f), Mathf.Max(i, s * 80.2f), 20.5f, 112f, 1.6f, 9f, "BagShade", 0f);
                Bx(t, "PostSeam", xa + 0.4f, xb - 0.4f, 77.5f, 79.5f, 0.8f, 8.6f, "Void", 0f); Bx(t, "PostSeam", xc0 + 0.4f, xc1 - 0.4f, 77.5f, 79.5f, 8f, 44f, "Void", 0f);
                float so = s * 120f, si = s * 107f;
                // боковина: сверху чёрная планка 39 мм, под ней красная рейка на пяти заклёпках (ступенька у заднего конца), ниже — ткань мешка
                Bx(t, "FrameSide", Mathf.Min(so, si), Mathf.Max(so, si), 78.9f, 118f, 44f, TopL, "BagPlastic", 0.0012f);
                Bx(t, "SideRed", Mathf.Min(s * 117.5f, si), Mathf.Max(s * 117.5f, si), 62.5f, 74.5f, 45f, 300f, "BagRed", 0.0004f);
                Bx(t, "SideRedEdge", Mathf.Min(s * 118.6f, si), Mathf.Max(s * 118.6f, si), 74f, 79.2f, 45f, 313f, "BagRed", 0.0004f);
                foreach (float rz in new[] { 53f, 108f, 166f, 225f, 285f })
                {
                    MeshObj(t, "SideScrew", BagButton(), P(s * 117.5f, 68f, rz), Quaternion.LookRotation(new Vector3(-s, 0, 0)), "ScrewZinc", false).transform.localScale = Vector3.one * 0.84f;   // те же винты с полукруглой головкой
                    Cyl(t, "SideScrewHex", P(s * 118.8f, 68f, rz), new Vector3(0.0028f, 0.0002f, 0.0028f), "HoleDull", Quaternion.Euler(0, 0, 90));
                }
                float ti = s * HoleX, to = s * 108f;
                Bx(t, "FrameTopSide", Mathf.Min(s * 80.5f, to), Mathf.Max(s * 80.5f, to), 110f, 118f, 44f, GreenEnd - 18f, "BagPlastic", 0f);
                Bx(t, "FrameTopSide", Mathf.Min(ti, to), Mathf.Max(ti, to), 110f, 118f, GreenEnd - 18f, TopL - 6f, "BagPlastic", 0f);
                Bx(t, "HoleRimSide", Mathf.Min(s * (HoleX - 6f), ti), Mathf.Max(s * (HoleX - 6f), ti), 111f, 116f, GreenEnd - 6f, HoleEnd - 15f, "BagRed", 0.0004f);
                foreach (float sz in new[] { 9f, 52f })
                {
                    Cyl(t, "TopScrewHole", P(s * 109f, 118.1f, sz), new Vector3(0.0130f, 0.0004f, 0.0130f), "Void");
                    Cyl(t, "TopScrewHead", P(s * 109f, 118.3f, sz), new Vector3(0.0092f, 0.0004f, 0.0092f), "PlasticBlack");
                    Cyl(t, "TopScrewHex", P(s * 109f, 118.5f, sz), new Vector3(0.0040f, 0.0004f, 0.0040f), "Void");
                }
                // штырёк с головкой у заднего края боковины — на нём мешок висит на направляющей
                Cyl(t, "RailPin", P(s * 125.5f, 104f, 308f), new Vector3(0.0065f, 0.0110f, 0.0065f), "Zinc", Quaternion.Euler(0, 0, 90));
                Cyl(t, "RailPinHead", P(s * 131.2f, 104f, 308f), new Vector3(0.0095f, 0.0022f, 0.0095f), "Zinc", Quaternion.Euler(0, 0, 90));
                Decal(t, "SideLogo", P(s * 120.3f, 101f, s > 0 ? 162f : 221f), new Vector2(0.2250f, 0.0209f), "T_BagLogo", Quaternion.Euler(0, s > 0 ? -90f : 90f, 0), true);
                Decal(t, "SideLabel", P(s * 120.3f, 101f, s > 0 ? 307f : 76f), new Vector2(0.0520f, 0.0150f), "T_BagLabel", Quaternion.Euler(0, s > 0 ? -90f : 90f, 0), true);
            }
            Bx(t, "FrameBack", -108f, 108f, 78.9f, 118f, TopL - 12f, TopL, "BagPlastic", 0.0012f);
            Bx(t, "FrameTopBack", -HoleX, HoleX, 110f, 118f, HoleEnd, TopL - 6f, "BagPlastic", 0f);
            Bx(t, "HoleRimBack", -HoleX, HoleX, 111f, 116f, HoleEnd - 25f, HoleEnd - 15f, "BagRed", 0.0004f);
            Bx(t, "HoleLedge", -HoleX, HoleX, 108f, 112f, HoleEnd - 15f, HoleEnd, "PlasticBlack", 0f);
            Decal(t, "InstallSticker", P(0f, 118.4f, 306.5f), new Vector2(0.1240f, 0.0430f), "T_BagInstall", Quaternion.Euler(90, 0, 0));
            Decal(t, "ArrowSilver", P(97f, 118.4f, 84f), new Vector2(0.0170f, 0.0016f), "T_BagInstall", Quaternion.Euler(90, 0, 0)).GetComponent<Renderer>().sharedMaterial = Mat("Zinc");
            Bx(t, "BagInside", -HoleX, HoleX, 88f, 90f, 77f, HoleEnd, "BagCloth", 0f);      // ткань мешка в проёме
            // окно: ткань в глубине и чёрная гребёнка по низу
            if (bracket) Bx(t, "WindowBack", -100f, 100f, 18f, 112f, 73f, 75f, "BagCloth", 0f);   // у запасного мешка ткань лежит глубже
            // по низу окна за скосом — ряд язычков 5 мм высотой с щелями через 24 мм, справа последний сходит наискось
            foreach (var (ca, cb) in new[] { (-80.5f, -75.6f), (-71.4f, -51.7f), (-47.3f, -27f), (-22.6f, -2.2f), (2.2f, 21.4f), (25.6f, 45f) }) Bx(t, "CombTab", ca, cb, 22f, 29f, 28.5f, 31f, "BagPlastic", 0.0004f);
            MeshObj(t, "CombTab", AdmMeshKit.Plate("bag_comb_end193", new[] { new Vector2(0.0494f, 0.0220f), new Vector2(0.0640f, 0.0220f), new Vector2(0.0630f, 0.0243f), new Vector2(0.0565f, 0.0290f), new Vector2(0.0494f, 0.0290f) }, 0.0025f, 'z'), P(0, 0, 29.8f), Quaternion.identity, "BagPlastic", false);
            Bx(t, "CombDark", -80f, 49f, 21f, 28.2f, 31.2f, 33f, "BagShade", 0f);
            // затвор: зелёная шторка с зубцами, за ней красная планка на четырёх винтах; справа красный фиксатор с кольцом
            Transform sh = shutterId != null ? Node(shutterId, t, Vector3.zero).transform : Group(t, "Shutter");
            Bx(sh, "GreenFront", -80f, 80f, 89.5f, 117.2f, 5f, 12f, "BagGreen", 0.0010f, shutterId != null);
            var plate = AdmMeshKit.Prism("bag_green_plate129", new[] { new Vector2(0.0050f, -0.0800f), new Vector2(0.1430f, -0.0800f), new Vector2(0.1640f, -0.0690f), new Vector2(0.1640f, 0.0690f), new Vector2(0.1430f, 0.0800f), new Vector2(0.0050f, 0.0800f) }, 0.0040f, 0.0004f);
            MeshObj(sh, "GreenPlate", plate, P(0, 116.4f, 0), Quaternion.Euler(0, 0, 90), "BagGreen", shutterId != null);
            // зубцы — длинные пальцы от лица до красной планки (60 мм), входят в её прорези; три длинных, четыре коротких — на 3 мм ниже кромки (три фото вместе)
            foreach (var (a, b, y) in new[] { (-27.6f, -17.8f, 73.3f), (-4.8f, 5.7f, 73.3f), (18.1f, 28.0f, 73.3f), (-75.5f, -56.6f, 86.3f), (-50f, -40.5f, 86.3f), (40.9f, 50.4f, 86.3f), (58.0f, 75.6f, 86.3f) })
            {
                Bx(sh, "Tooth", a, b, y, 91f, 7.5f, 9.5f, "BagGreen", 0.0005f);
                Bx(sh, "ToothBody", a, b, y, 91f, 9f, 68.2f, "BagGreenShade", 0f);   // бока и низ пальцев в тени
                Bx(sh, "ToothSlot", a - 0.9f, b + 0.9f, y - 1.0f, 91f, 67.4f, 68.1f, "BagShade", 0f);
            }
            Bx(sh, "PegNotch", -3.7f, 3.7f, 108.0f, 115.0f, 4.8f, 5.2f, "BagGreenDark", 0f);
            // рельеф на плите: стрелка к лицу, длинная двойная стрелка и углубление под пальцы
            Bx(sh, "GripRecess", -56f, 56f, 118.2f, 118.6f, 88f, 107f, "BagGreenDark", 0f);
            Bx(sh, "GripFloor", -54f, 54f, 118.3f, 118.7f, 89f, 105f, "BagGreen", 0f);
            Bx(sh, "ArrowLong", -60f, 60f, 118.2f, 118.6f, 82.6f, 85.4f, "BagGreenDark", 0f);
            foreach (float s in new[] { -1f, 1f })
                foreach (float q in new[] { -1f, 1f })
                    Bx(sh, "ArrowTip", -5f, 5f, 118.2f, 118.6f, -0.9f, 0.9f, "BagGreenDark", 0f).transform.SetLocalPositionAndRotation(P(s * 62.5f, 118.4f, 84f + q * 2.4f), Quaternion.Euler(0, s * q * 30f, 0));
            Bx(sh, "ArrowUp", -1.6f, 1.6f, 118.2f, 118.6f, 14f, 28f, "BagGreenDark", 0f);
            foreach (float q in new[] { -1f, 1f })
                Bx(sh, "ArrowUpTip", -4f, 4f, 118.2f, 118.6f, -0.8f, 0.8f, "BagGreenDark", 0f).transform.SetLocalPositionAndRotation(P(q * 2.6f, 118.4f, 12f), Quaternion.Euler(0, q * 50f, 0));
            Bx(sh, "RedBar", -105f, 105f, 56f, 112f, 68f, 72f, "BagRedDeep", 0f);   // глубина 68 мм: только при ней винты с двух камер встают симметрично, ±19,8 и ±82,5 мм
            foreach (float sx in new[] { -82.5f, -19.8f, 19.8f, 82.5f })
            {
                MeshObj(sh, "BarScrew", BagButton(), P(sx, 62.8f, 68f), Quaternion.identity, "ScrewZinc", false);
                Cyl(sh, "BarScrewHex", P(sx, 62.8f, 66.6f), new Vector3(0.0034f, 0.0002f, 0.0034f), "HoleDull", Quaternion.Euler(90, 0, 0));
            }
            Bx(sh, "RedRib", -80.2f, -77.2f, 79.5f, 91f, 8f, 10f, "LatchRed", 0.0004f); Bx(sh, "RedRibBody", -80.2f, -77.2f, 79.5f, 91f, 9.5f, 68f, "BagRedDeep", 0f);   // ребро слева, вдоль стенки окна
            // фиксатор: планка с двумя стойками, под ней язычок с косынками по бокам и оттиснутой стрелкой (bag_installed_spare_left и v5_safe_bag_box крупно, сошлись до 0,5 мм)
            Bx(sh, "LatchBar", 44.1f, 80.2f, 79.2f, 86f, 6f, 17f, "LatchRed", 0.0014f);
            Bx(sh, "LatchPost", 51.6f, 57.6f, 85f, 89.4f, 6.2f, 14f, "LatchRed", 0.0006f);
            Bx(sh, "LatchPost", 77.0f, 80.2f, 85f, 89.4f, 6.2f, 14f, "LatchRed", 0.0006f);
            MeshObj(sh, "LatchTongue", AdmMeshKit.Plate("bag_latch_tongue193", new[] { new Vector2(0.0563f, 0.0800f), new Vector2(0.0574f, 0.0614f), new Vector2(0.0734f, 0.0614f), new Vector2(0.0757f, 0.0800f) }, 0.0100f, 'z'), P(0, 0, 11.3f), Quaternion.identity, "LatchRed", false);
            MeshObj(sh, "LatchGusset", AdmMeshKit.Plate("bag_latch_gl193", new[] { new Vector2(0.0488f, 0.0796f), new Vector2(0.0565f, 0.0796f), new Vector2(0.0572f, 0.0700f) }, 0.0070f, 'z'), P(0, 0, 11.3f), Quaternion.identity, "LatchRed", false);
            MeshObj(sh, "LatchGusset", AdmMeshKit.Plate("bag_latch_gr193", new[] { new Vector2(0.0755f, 0.0796f), new Vector2(0.0798f, 0.0796f), new Vector2(0.0748f, 0.0722f) }, 0.0070f, 'z'), P(0, 0, 11.3f), Quaternion.identity, "LatchRed", false);
            MeshObj(sh, "LatchArrow", AdmMeshKit.Plate("bag_latch_arrow193", new[] { new Vector2(0.0652f, 0.0785f), new Vector2(0.0652f, 0.0718f), new Vector2(0.0636f, 0.0718f), new Vector2(0.0674f, 0.0634f), new Vector2(0.0709f, 0.0718f), new Vector2(0.0683f, 0.0718f), new Vector2(0.0683f, 0.0785f) }, 0.0003f, 'z'), P(0, 0, 6.2f), Quaternion.identity, "LatchLine", false);
            Bx(sh, "LatchTab", 65.0f, 67.6f, 56.8f, 62f, 9.5f, 11.5f, "Cream", 0.0003f);
            MeshObj(sh, "LatchRing", AdmMeshKit.Lathe("bag_ring193", Ring(0.0106f, 0.00055f)), P(66.3f, 49.0f, 10.5f), Quaternion.identity, "Chrome", false);
            if (shutterId != null)
            {
                // штырёк и номерная пломба-стяжка: петля через штырёк, корпус наискосок, широкий флажок вниз влево, хвост вниз вправо
                BuildSeal(sh, P, 1f, 68f, "T_SealA");
                // вторая пломба — на молнии справа под рамой (фото заказчика 26.12): спереди виден хвостик, флажок висит вдоль бока мешка
                Box(t, "ZipPull", P(87f, -3f, 58f), new Vector3(0.0070f, 0.0130f, 0.0030f), "Chrome", false, 0.0008f);
                MeshObj(t, "SealLoop2", AdmMeshKit.Tube("bag_seal2_loop", new[] { P(92f, -13f, 74f), P(90f, -6f, 70f), P(87f, -1f, 62f), P(85f, -5f, 56f), P(88f, -12f, 60f), P(92f, -15f, 72f) }, 0.0014f, 8, 6), Vector3.zero, Quaternion.identity, "SealRed", false);
                MeshObj(t, "SealTail2", AdmMeshKit.Tube("bag_seal2_tail", new[] { P(92f, -15f, 72f), P(88f, -6f, 50f), P(86f, -8f, 38f), P(92f, -34f, 34f), P(99f, -72f, 33f) }, 0.0012f, 8, 6), Vector3.zero, Quaternion.identity, "SealRed", false);
                SealTag(t, "SealTag2", P(94f, -14f, 78f), Quaternion.Euler(0, -82f, 0) * Quaternion.Euler(0, 0, 5f), "T_SealB");
            }
            if (!bracket) return;
            // светлая скоба над рамой — часть сейфа (на снятом мешке её нет): остаётся на месте, когда мешок вынимают. Спереди планка с вырезом-ручкой,
            // по бокам отгибы вниз на 60 мм
            var gb = Group(t.parent, "BagGuideBracket"); gb.localPosition = t.localPosition; gb.localRotation = t.localRotation; gb.localScale = t.localScale;
            {
                // верх направляющей отогнут так же, как её боковые створки: кромка впереди на 7 мм выше сгиба, вырез-ручка до самого сгиба; дальше полка уходит вглубь, в тень
                // (S4 и S7 вместе; до 24.12 тут стояла отвесная планка, и светлого было втрое больше, чем на фото)
                float fl = Mathf.Sqrt(0.0220f * 0.0220f + 0.0070f * 0.0070f), hh = fl / 2f;
                var bp = new List<Vector2> { new Vector2(-0.1180f, -hh), new Vector2(0.1180f, -hh), new Vector2(0.1205f, hh - 0.0015f), new Vector2(0.1190f, hh), new Vector2(0.0465f, hh) };
                for (int k = 0; k <= 8; k++) { float a = k / 8f * Mathf.PI / 2f; bp.Add(new Vector2(0.0355f + 0.0085f * Mathf.Cos(a), -hh + 0.0100f - 0.0085f * Mathf.Sin(a))); }
                for (int k = 8; k >= 0; k--) { float a = k / 8f * Mathf.PI / 2f; bp.Add(new Vector2(-0.0355f - 0.0085f * Mathf.Cos(a), -hh + 0.0100f - 0.0085f * Mathf.Sin(a))); }
                bp.Add(new Vector2(-0.0465f, hh)); bp.Add(new Vector2(-0.1190f, hh)); bp.Add(new Vector2(-0.1205f, hh - 0.0015f));
                MeshObj(gb, "BracketFront", AdmMeshKit.Plate("bag_bracket193", bp.ToArray(), 0.0016f, 'z'), P(0f, 133f, 5f), Quaternion.Euler(-Mathf.Atan2(0.0220f, 0.0070f) * Mathf.Rad2Deg, 0, 0), "BracketBeige", false);
                Bx(gb, "BracketDeep", -118f, 118f, 128.8f, 130.2f, 15.6f, 154f, "BracketShade", 0f);   // до проёма, куда падают купюры (с 164 мм)
            }
        }

        static Vector2[] Ring(float r, float t)
        {
            var p = new Vector2[17];
            for (int i = 0; i <= 16; i++) { float a = i / 16f * Mathf.PI * 2f; p[i] = new Vector2(r + Mathf.Cos(a) * t, Mathf.Sin(a) * t); }
            return p;
        }

        // Мешок: полуширина (мм) по доле высоты от рамы вниз — с двух фото; передняя поверхность — от лица рамы (мм)
        static readonly Vector2[] BagHW = { new Vector2(0f, 102f), new Vector2(0.16f, 106f), new Vector2(0.22f, 110f), new Vector2(0.38f, 128f), new Vector2(0.53f, 149f), new Vector2(0.67f, 166f), new Vector2(0.81f, 178f), new Vector2(0.90f, 183f), new Vector2(0.925f, 181.5f), new Vector2(0.95f, 178f), new Vector2(0.972f, 171f), new Vector2(0.988f, 161f), new Vector2(1f, 145f) };   // safe_open_bag, bag_installed_spare_left и v5_safe_bag_box вместе
        static readonly Vector2[] BagZF = { new Vector2(0f, 50f), new Vector2(0.10f, 48f), new Vector2(0.33f, 36f), new Vector2(0.60f, 14f), new Vector2(0.77f, 3f), new Vector2(0.95f, 1f), new Vector2(1f, 9f) };   // низ мешка вровень с лицом рамы
        // складки лица мешка: u0, v0, u1, v1, полуширина, высота в мм (bag_installed_spare_left и safe_open_bag)
        static readonly float[][] BagFolds = {
            new[] { 0.56f, 0.02f, -0.49f, 0.32f, 0.055f, 6.5f }, new[] { 0.28f, 0.02f, -0.66f, 0.22f, 0.050f, 5f }, new[] { 0.92f, 0.04f, 0.16f, 0.31f, 0.055f, 6f }, new[] { 0.86f, 0.26f, 0.93f, 0.50f, 0.060f, 5f },
            new[] { -0.80f, 0.36f, -0.93f, 0.60f, 0.060f, 5f }, new[] { 0.80f, 0.62f, 0.52f, 0.86f, 0.080f, 3.5f }, new[] { 0.44f, 0.42f, 0.86f, 0.34f, 0.045f, 4f }, new[] { -0.62f, 0.72f, -0.80f, 0.92f, 0.080f, 3f } };
        const float BagU1 = 0.86f, BagU2 = 0.92f, BagSeam = 0.888f;   // доля лица, шва и боковины по поперечной координате
        const float BagNeckTop = 0.106f, BagNeckFree = 0.0595f;       // горловина над низом рамы: верх зажат в раме, ниже красных планок ткань свободна
        /// <summary>Горловина: ткань приклёпана под красными планками по бокам и за красной планкой затвора, оттуда спускается сквозь раму к мешку.
        /// y — над верхом BagPoint, до BagNeckTop.</summary>
        static Vector3 BagNeck(float u, float y, float H, float side)
        {
            const float hw = 0.1065f, front = 0.0465f, back = 0.3130f, r = 0.004f, mid = (front + back) / 2f, half = (back - front) / 2f;
            float au = Mathf.Abs(u), su = u < 0f ? -1f : 1f, xs, dz;
            if (au <= BagU1) { xs = au / BagU1 * (hw - r); dz = 0f; }
            else if (au <= BagU2) { float q = (au - BagU1) / (BagU2 - BagU1) * Mathf.PI / 2f; xs = hw - r + r * Mathf.Sin(q); dz = r * (1f - Mathf.Cos(q)); }
            else { xs = hw; dz = Mathf.Lerp(r, half, (au - BagU2) / (1f - BagU2)); }
            if (side < 0f && au < 0.72f) dz = 0.0300f * (1f - Mathf.SmoothStep(0f, 1f, (au - 0.695f) / 0.02f));   // за окном рамы ткань лежит на 30 мм глубже: окно глубокое, до красной планки 70 мм
            var top = new Vector3(su * xs, y, mid + side * (half - dz));
            float t = Mathf.SmoothStep(0f, 1f, (BagNeckFree - y) / BagNeckFree);
            var low = BagPoint(u, 0f, H, side); low.y = y;
            var p = Vector3.Lerp(top, low, t);
            if (au > BagU2) p.x += su * (0.0020f + 0.0011f * Mathf.Sin(p.z * 108f + 0.7f)) * Mathf.Sin(t * Mathf.PI);   // между заклёпками ткань чуть собрана
            return p;
        }
        static float BagLerp(Vector2[] t, float v)
        {
            for (int i = 1; i < t.Length; i++) if (v <= t[i].x) { float u = Mathf.InverseLerp(t[i - 1].x, t[i].x, v); return Mathf.Lerp(t[i - 1].y, t[i].y, u * u * (3f - 2f * u) * 0.35f + u * 0.65f); }
            return t[t.Length - 1].y;
        }
        /// <summary>Точка ткани: u −1…1 поперёк, v 0…1 сверху вниз, side −1 — лицо, +1 — тыл. z — от лица рамы вглубь.</summary>
        static Vector3 BagPoint(float u, float v, float H, float side)
        {
            float hw = BagLerp(BagHW, v) * 0.001f, front = BagLerp(BagZF, v) * 0.001f, back = Mathf.Lerp(0.285f, 0.300f, v), mid = (front + back) / 2f, half = (back - front) / 2f;
            // сумка сшита из полотнищ: лицо плоское от шва до шва, по шву кант, дальше боковина (safe_open_bag, bag_installed_spare_left, v5_safe_bag_box)
            float low = Mathf.SmoothStep(0f, 1f, (v - 0.08f) / 0.35f), r = Mathf.Lerp(0.016f, 0.005f, low), au = Mathf.Abs(u), su = u < 0f ? -1f : 1f, xs, dz;
            if (au <= BagU1) { xs = au / BagU1 * (hw - r); dz = 0f; }
            else if (au <= BagU2) { float q = (au - BagU1) / (BagU2 - BagU1) * Mathf.PI / 2f; xs = hw - r + r * Mathf.Sin(q); dz = r * (1f - Mathf.Cos(q)); }
            else { float q = (au - BagU2) / (1f - BagU2); xs = hw - Mathf.Lerp(0.002f, 0.009f, low) * Mathf.Sin(q * Mathf.PI / 2f); dz = Mathf.Lerp(r, half, q); }
            if (v > 0.982f) { float q = Mathf.Min(1f, (v - 0.982f) / 0.018f); dz = Mathf.Max(dz, 0.007f * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)))); }
            float x = su * xs - Mathf.Lerp(0.009f, 0.026f, Mathf.SmoothStep(0f, 1f, v * 1.6f)), y = -v * H;   // мешок висит со сдвигом влево: у рамы 9 мм, ниже 20–26 (три фото)
            // мягкие складки: наискосок от рамы к карману и у боков, на уровне рамы и дна их нет
            float env = Mathf.Sin(Mathf.Clamp01(v * 1.05f) * Mathf.PI) * (1f - u * u);
            float fold = env * (0.0030f * Mathf.Sin(9f * (v + 0.55f * u) + 0.6f) + 0.0018f * Mathf.Sin(17f * (v * 0.6f - u) + 2.1f) + 0.0010f * Mathf.Sin(41f * u + 13f * v));
            if (side < 0f) foreach (var f in BagFolds)
            {   // складка — валик с крутым краем вдоль отрезка (u0,v0)–(u1,v1)
                var a = new Vector2(f[0], f[1]); var d = new Vector2(f[2], f[3]) - a; float t = Vector2.Dot(new Vector2(u, v) - a, d) / d.sqrMagnitude; var q = new Vector2(u, v) - a - d * Mathf.Clamp01(t);
                float w = q.magnitude / f[4], sd = Mathf.Sign(d.x * q.y - d.y * q.x) * w, tp = Mathf.SmoothStep(0f, 1f, (t + 0.12f) / 0.3f) * Mathf.SmoothStep(0f, 1f, (1.12f - t) / 0.45f);
                fold += 0.001f * f[5] * tp * (Mathf.Exp(-w * w) + 0.55f * sd * Mathf.Exp(-0.5f * w * w));
            }
            return new Vector3(x, y, mid + side * (half - dz + fold * (1f - dz / half)));
        }
        /// <summary>Сложенная ткань запасного мешка в осях рамы (y — от середины рамы, −y — к левой стенке сейфа, −x — вверх): ком 62×187×200 мм,
        /// верх чуть выше рамы, заломы идут сверху вниз. strap — перекинутая лямка поверх кома.</summary>
        static Mesh SpareClothMesh(string key, bool strap)
        {
            const int NU = 96, NV = 60;
            Vector3 Pt(float a, float v, float lift)
            {
                float cv = Mathf.Cos(v), sv = Mathf.Sin(v), ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float Pw(float q, float e) => Mathf.Sign(q) * Mathf.Pow(Mathf.Abs(q), e);
                float hy = Pw(cv, 0.42f);
                var n = new Vector3(Pw(ca, 0.75f) * hy, Pw(sv, 0.80f), Pw(sa, 0.62f) * hy);       // мир: x — вправо, y — вверх, z — вглубь
                float Rg(float q) { float t = q - Mathf.Floor(q); return 1f - 2f * Mathf.Abs(t - 0.5f); }   // залом
                float Sm(float q) { float t = Rg(q); return t * t * (3f - 2f * t); }
                float up = n.y * 0.5f + 0.5f;
                // заломы идут сверху вниз и переваливают через верх: зависят от глубины и поперечной координаты, к низу расходятся
                float f = 0.0085f * (Sm(n.z * 0.95f + 0.30f * n.x + 0.10f * n.y + 0.15f) - 0.5f) + 0.0055f * (Sm(n.z * 2.1f - 0.55f * n.x - 0.35f * n.y + 0.40f) - 0.5f)
                        + 0.0045f * (Sm(n.y * 1.3f + 0.60f * n.z + 0.35f * n.x) - 0.5f) + 0.0020f * (Sm(n.y * 3.1f - 1.4f * n.z + 0.7f * n.x) - 0.5f);
                float dip = -0.024f * Mathf.Exp(-Mathf.Pow((n.x - 0.30f) / 0.24f, 2f)) * Mathf.SmoothStep(0.45f, 1f, up);    // провал между двумя складками сверху
                float slope = 0.034f * Mathf.Min(0f, n.z + 0.15f) * up;                                                          // к двери верх ниже
                float belly = -0.007f * Mathf.Exp(-Mathf.Pow((n.y + 0.35f) / 0.35f, 2f)) * Mathf.Max(0f, -n.x);
                var w = new Vector3(-0.1785f + n.x * 0.0300f + belly, 0.1690f + n.y * 0.0900f + dip + slope, 0.0150f + n.z * 0.0980f);
                var nr = new Vector3(n.x / 0.030f, n.y / 0.090f, n.z / 0.098f).normalized;
                w += nr * (f + lift);
                w.x = Mathf.Max(w.x, -0.2112f); w.y = Mathf.Max(w.y, FloorY + 0.0010f);
                // мир → узел рамы (рама стоит: +y рамы — вправо, −x рамы — вверх)
                float cx = -0.1900f + BagFrameH * BagK / 2f, cy = FloorY + BagFrameW * BagK / 2f, cz = -0.1260f + BagFrameD * BagK / 2f;
                return new Vector3(-(w.y - cy) / BagK, (w.x - cx) / BagK, (w.z - cz) / BagK);
            }
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            if (strap)
            {
                const int M = 48, K = 4;   // лямка: по левой передней стороне снизу, через верх
                for (int i = 0; i <= M; i++)
                    for (int k = 0; k <= K; k++)
                    {
                        float v = Mathf.Lerp(-0.95f, 1.32f, i / (float)M), a = Mathf.PI * 1.5f - 0.10f + (k / (float)K - 0.5f) * 0.62f;
                        verts.Add(Pt(a, v, 0.0022f)); uvs.Add(new Vector2(k / (float)K * 0.11f, i / (float)M * 0.75f));
                    }
                for (int i = 0; i < M; i++) for (int k = 0; k < K; k++) { int q = i * (K + 1) + k, r = q + K + 1; tris.AddRange(new[] { q, r, q + 1, q + 1, r, r + 1 }); }
            }
            else
            {
                for (int j = 0; j <= NV; j++)
                    for (int i = 0; i <= NU; i++)
                    { var p = Pt(i * Mathf.PI * 2f / NU, Mathf.Lerp(-1.565f, 1.565f, j / (float)NV), 0f); verts.Add(p); uvs.Add(new Vector2((p.y + p.z) * 4f, p.x * 4f)); }
                for (int j = 0; j < NV; j++) for (int i = 0; i < NU; i++) { int q = j * (NU + 1) + i, r = q + NU + 1; tris.AddRange(new[] { q, r, q + 1, q + 1, r, r + 1 }); }
            }
            var m = new Mesh { name = key };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateNormals();
            // наружу ли грани: сверка нормали с направлением от середины кома
            var mid = Vector3.zero; foreach (var p in verts) mid += p; mid /= verts.Count; if (strap) mid += new Vector3(0.04f, 0f, 0.05f);
            float dot = 0f; var ns = m.normals; for (int i = 0; i < verts.Count; i++) dot += Vector3.Dot(ns[i], (verts[i] - mid).normalized);
            if (dot < 0f) { tris.Reverse(); m.SetTriangles(tris, 0); m.RecalculateNormals(); }
            m.RecalculateTangents();
            return AdmMeshKit.Save(key, m);
        }

        /// <summary>Мешок: передняя и задняя поверхности, сшитые по бокам, с закрытым дном.</summary>
        static Mesh BagMesh(string key, float H)
        {
            // поперёк: боковина, шов, лицо, шов, боковина; вдоль: горловина в раме, полотно, к дну чаще
            var us = new List<float>(); var vs = new List<float>();
            void Seg(List<float> t, float a, float b, int n) { for (int k = 0; k < n; k++) t.Add(Mathf.Lerp(a, b, k / (float)n)); }
            Seg(us, -1f, -BagU2, 6); Seg(us, -BagU2, -BagU1, 5); Seg(us, -BagU1, BagU1, 58); Seg(us, BagU1, BagU2, 5); Seg(us, BagU2, 1f, 6); us.Add(1f);
            Seg(vs, -1f, -BagNeckFree / BagNeckTop, 2); Seg(vs, -BagNeckFree / BagNeckTop, 0f, 12); Seg(vs, 0f, 0.90f, 74); Seg(vs, 0.90f, 0.98f, 12); Seg(vs, 0.98f, 1f, 8); vs.Add(1f);
            int NU = us.Count - 1, NV = vs.Count - 1;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int b0 = verts.Count; float sd = side == 0 ? -1f : 1f;
                for (int j = 0; j <= NV; j++)
                {
                    int r0 = verts.Count;
                    for (int i = 0; i <= NU; i++) verts.Add(vs[j] < 0f ? BagNeck(us[i], -vs[j] * BagNeckTop, H, sd) : BagPoint(us[i], vs[j], H, sd));
                    // развёртка — по длине ткани от середины лица, чтобы на боковине плетение не тянулось
                    var len = new float[NU + 1]; for (int i = 1; i <= NU; i++) { var d = verts[r0 + i] - verts[r0 + i - 1]; len[i] = len[i - 1] + Mathf.Sqrt(d.x * d.x + d.z * d.z); }
                    for (int i = 0; i <= NU; i++) uvs.Add(new Vector2((len[i] - len[NU] / 2f) * 4f, verts[r0 + i].y * 4f));
                }
                for (int j = 0; j < NV; j++)
                    for (int i = 0; i < NU; i++)
                    {
                        int a = b0 + j * (NU + 1) + i, c = a + NU + 1;
                        if (side == 0) { tris.Add(a); tris.Add(a + 1); tris.Add(c); tris.Add(a + 1); tris.Add(c + 1); tris.Add(c); }
                        else { tris.Add(a); tris.Add(c); tris.Add(a + 1); tris.Add(a + 1); tris.Add(c); tris.Add(c + 1); }
                    }
            }
            // дно: полоса между нижними кромками лица и тыла
            int f0 = NV * (NU + 1), k0 = (NV + 1) * (NU + 1) + NV * (NU + 1);
            for (int i = 0; i < NU; i++) { tris.Add(f0 + i); tris.Add(f0 + i + 1); tris.Add(k0 + i); tris.Add(f0 + i + 1); tris.Add(k0 + i + 1); tris.Add(k0 + i); }
            var m = new Mesh { name = key };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return AdmMeshKit.Save(key, m);
        }

        // Дверь и рамка по фронтальному чертежу PNR_mestov5 (008-037, ширина 492/484, высота 679):
        // рамка вокруг двери ≈29 мм по бокам, ≈26 мм сверху и снизу; дверь утоплена заподлицо с рамкой,
        // зазор ≈1.5 мм; петли слева — ось перед плоскостью двери; замок по центру ≈0.62 ширины, на высоте ≈271 мм.
        const float InL = 0.068f, InR = 0.018f, InT = 0.017f, InB = 0.016f; // отступы кожуха 334×453 мм от кромок наружного листа (два фото вместе, ±2 мм)
        static readonly float[] RigelY = { 0.404f, 0.298f, 0.187f, 0.087f }, RigelTopX = { 0.152f, 0.278f };   // от низа двери / от её кромки у петель
        const float RigelZ = 0.039f;                                         // ось ригелей от лицевой плоскости двери
        const float FrameSide = 0.024f, FrameTop = 0.038f, FrameBottom = 0.031f, DoorGap = 0.0045f, DoorGapT = 0.004f, DoorGapB = 0.002f;   // решено по двум фото v5 (receipt, pax)
        static float DoorW => SafeW - 2 * FrameSide - 2 * DoorGap;
        static float DoorH => SafeH - FrameTop - FrameBottom - DoorGapT - DoorGapB;
        static float DoorCY => FrameBottom + DoorGapB + DoorH / 2f;
        // петли v5 (v5_front_printer_receipt, v5_front_printer_pax): ось — по левой кромке сейфа, нос Ø26 мм касается рамки
        const float HingeX = 0.0104f, HingeZ = 0.0127f, HingeR = 0.0129f;
        static readonly float[] HingeTops = { 0.4717f, 0.130f };   // верх клина верхней и нижней петли, высота клина 37 мм, цилиндра под ним 34 мм
        const float HingeWedgeH = 0.036f, HingeBarrelH = 0.036f;

        /// <summary>Винт с плоско-выпуклой головкой под крест, смотрит вверх (или по rot): головка и шлиц видны на всех крупных фото v5.</summary>
        static void PanScrew(Transform p, string n, Vector3 pos, float dia, float turn, Quaternion? rot = null)
        {
            var g = Group(p, n); g.localPosition = pos; g.localRotation = rot ?? Quaternion.identity;
            MeshObj(g, "Head", AdmMeshKit.Lathe("pan_unit191", new[] { new Vector2(0.5f, 0f), new Vector2(0.5f, -0.09f), new Vector2(0.47f, -0.16f), new Vector2(0.36f, -0.22f), new Vector2(0.18f, -0.25f), new Vector2(0.0001f, -0.26f) }, 32), Vector3.zero, Quaternion.Euler(90, 0, 0), "ScrewZinc", false).transform.localScale = Vector3.one * dia;
            foreach (float a in new[] { turn, turn + 90f }) Box(g, "Slot", new Vector3(0, dia * 0.254f, 0), new Vector3(dia * 0.46f, dia * 0.030f, dia * 0.085f), "BoltDull", false, 0f).transform.localRotation = Quaternion.Euler(0, a, 0);
        }

        /// <summary>Верх крышки головы: лист 2 мм лежит на отбортовках (111 мм от дна) — на 6 мм ниже верха пластиковых панелей (v5_top_view, v5_top_zones_full_out).</summary>
        const float LidTop = SafeH + HeadH - 0.006f;

        static void BuildFrame(Transform body)
        {
            float hw = SafeW / 2f;
            // рамка — один лист без швов в углах, наружные углы скруглены (v5_front_printer_receipt, нижний левый угол крупно)
            MeshObj(body, "Frame", AdmMeshKit.FrameRing("safe_frame193", SafeW + 0.0002f, SafeH, 0.0050f, FrameSide + 0.0001f, FrameBottom, SafeW - FrameSide + 0.0001f, SafeH - FrameTop, 0.0010f, 0.0007f, 0.0145f), new Vector3(-hw - 0.0001f, 0, SafeFront), Quaternion.identity, "Steel", true);
            foreach (var (nx, fxc, fyc, fw, fh) in new[] { ("L", -hw + FrameSide / 2f, SafeH / 2f, FrameSide, SafeH), ("R", hw - FrameSide / 2f, SafeH / 2f, FrameSide, SafeH), ("Top", 0f, SafeH - FrameTop / 2f, SafeW - 2 * FrameSide + 0.004f, FrameTop), ("Bottom", 0f, FrameBottom / 2f, SafeW - 2 * FrameSide + 0.004f, FrameBottom) })
                Box(body, "FrameBack_" + nx, new Vector3(fxc, fyc, SafeFront + 0.0218f), new Vector3(fw - 0.0004f, fh - 0.0004f, 0.0164f), "Steel", true, 0f);   // тело рамки за листом: сзади она закрыта
            // тёмный зазор вокруг двери (дно щели)
            // только узкая полоса по контуру проёма: сплошная пластина закрывала проём и при открытой двери не было видно сейфа
            {
                // боковой притвор 10,8 мм, верхний 10,4; нижний — кромка дна (стоит на 7,5 мм выше порога рамки)
                float rx = SafeW / 2f - FrameSide, ry0 = FrameBottom, ry1 = SafeH - FrameTop, rz = SafeFront + 0.0185f;
                Box(body, "DoorRecess_T", new Vector3(0, ry1 - 0.0052f, rz), new Vector3(2f * rx, 0.0104f, 0.012f), "SteelInSafe", false, 0.0012f);
                Box(body, "DoorRecess_L", new Vector3(-rx + 0.0054f, (ry0 + ry1) / 2f, rz), new Vector3(0.0108f, ry1 - ry0, 0.012f), "SteelInSafe", false, 0.0012f);
                Box(body, "DoorRecess_R", new Vector3(rx - 0.0054f, (ry0 + ry1) / 2f, rz), new Vector3(0.0108f, ry1 - ry0, 0.012f), "SteelInSafe", false, 0.0012f);
            }
            foreach (float gs in new[] { -1f, 1f }) Box(body, "FrameInner", new Vector3(gs * (hw - FrameSide - 0.0002f), (FrameBottom + SafeH - FrameTop) / 2f, SafeFront + 0.0080f), new Vector3(0.0004f, SafeH - FrameTop - FrameBottom - 0.001f, 0.0110f), "ShelfBlack", false, 0f);
            // заклёпок на рамке v5 нет (все фото v5; на условном чертеже они нарисованы)
            // ответные гнёзда ригелей в правой стойке и в верхней перекладине
            for (int i = 0; i < 4; i++)
                Box(body, "RigelSocket", new Vector3(hw - FrameSide + 0.004f, DoorCY - DoorH / 2f + RigelY[i], SafeFront + RigelZ), new Vector3(0.008f, 0.03f, 0.03f), "Rubber", false, 0.001f);
            // неподвижные половины петель на корпусе
            foreach (float ht in HingeTops)
            {
                float y = ht - HingeWedgeH - 0.0005f - HingeBarrelH / 2f;
                Cyl(body, "HingeBarrelBody", new Vector3(-hw + HingeX, y, SafeFront - HingeZ), new Vector3(2f * HingeR, HingeBarrelH, 2f * HingeR), "Steel");
                Box(body, "HingeWebBody", new Vector3(-hw + HingeX, y, SafeFront - 0.004f), new Vector3(0.014f, HingeBarrelH, 0.010f), "Steel", false, 0.0008f);
            }
        }

        static GameObject _sensLock; static GameObject _sensShutter;

        /// <summary>Гофра с кабелем двери (фото v5_safe_bag_box, safe_open_bag): чёрная гофрированная трубка ≈15 мм выходит из левой
        /// стенки сейфа вверху ближе к фронту и дугой уходит в дверь у петель; при открывании двери изгибается (FlexConduit).</summary>
        static void BuildDoorConduit()
        {
            var body = _root.Find("SafeBody");
            var door = _root.Find(AdmMachine.SafeDoorId);
            if (body == null || door == null) return;
            float wallX = -SafeW / 2f + Wall;
            var a = new GameObject("ConduitWallEnd").transform; a.SetParent(body, false);
            a.localPosition = new Vector3(-0.1795f, 0.4420f, SafeFront + 0.1270f);   // верх гофры — внутри короба датчика (пересечение лучей трёх фото)
            a.localRotation = Quaternion.LookRotation(new Vector3(0f, -1f, 0f), Vector3.forward);
            var bt = new GameObject("ConduitDoorEnd").transform; bt.SetParent(door, false);
            bt.localPosition = new Vector3(FrameSide + DoorGap - HingeX + 0.0410f, 0.3863f - DoorH / 2f, HingeZ + 0.0622f);   // внутри втулки: между скобой и гофрой просвета нет   // из втулки скобы на кромке кожуха
            bt.localRotation = Quaternion.LookRotation(new Vector3(-0.94f, -0.10f, 0.20f).normalized, Vector3.up);
            var go = new GameObject("DoorConduit");
            go.transform.SetParent(body, false);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat("ConduitBlack");
            var fc = go.AddComponent<FlexConduit>(); fc.a = a; fc.b = bt; fc.radius = 0.0052f; fc.slack = 0.052f; fc.pullA = 0.230f; fc.pullB = 0.060f; fc.sagB = 0.020f; fc.ribPitch = 0.0033f;
            fc.Rebuild();
        }

        /// <summary>Ригель: хромированный палец Ø22 мм с фаской ≈1,2 мм на торце (safe_door_bolts крупно). dir — куда выходит.</summary>
        static GameObject Rigel(Transform parent, string name, Vector3 pos, Vector3 dir)
        {
            const float R = 0.011f, L = 0.0225f, C = 0.0012f;
            var mesh = AdmMeshKit.Lathe("rigel124", new[] { new Vector2(R, L), new Vector2(R, -L + C), new Vector2(R, -L + C), new Vector2(R - C, -L), new Vector2(R - C, -L), new Vector2(0.00001f, -L) }, 40);
            var go = MeshObj(parent, name, mesh, pos, Quaternion.LookRotation(-dir, Vector3.forward), "RigelChrome", false);
            go.AddComponent<BoxCollider>();
            Cyl(go.transform, "Face", new Vector3(0, 0, -L - 0.0001f), new Vector3(2f * (R - C) - 0.0004f, 0.0004f, 2f * (R - C) - 0.0004f), "RigelFace", Quaternion.Euler(90, 0, 0));   // торец — ровный светлый хром
            return go;
        }

        static void BuildDoor()
        {
            float w = DoorW, h = DoorH, hw = SafeW / 2f;
            // Узел — на оси петель; дверь открывается наружу (поворот вокруг Y на +100°)
            var door = Node(AdmMachine.SafeDoorId, _root, new Vector3(-hw + HingeX, DoorCY, SafeFront - HingeZ));
            var dc = door.GetComponent<AdmComponent>();
            dc.motion = MotionKind.Hinge; dc.axis = Vector3.up; dc.amount = 108f;
            var t = door.transform;
            float x0 = FrameSide + DoorGap - HingeX;   // левая кромка двери в локальных координатах
            float zf = HingeZ;                          // лицевая плоскость двери = плоскость рамки
            float zb = zf + DoorT;                      // внутренняя плоскость
            float cx = x0 + w / 2f;
            Box(t, "Outer", new Vector3(cx, 0, zf + DoorSlab / 2f), new Vector3(w, h, DoorSlab), "Steel", true, 0.0015f);
            // Основание под кожухом: кожух уже листа — у петель на 76 мм, у замка на 18, сверху 17, снизу 16 мм
            float ib0 = x0 + InL, ib1 = x0 + w - InR, iy0 = -h / 2f + InB, iy1 = h / 2f - InT;
            Box(t, "Inner", new Vector3((ib0 + ib1) / 2f, (iy0 + iy1) / 2f, zf + DoorSlab + (DoorT - DoorSlab) / 2f), new Vector3(ib1 - ib0 - 0.0016f, iy1 - iy0 - 0.0016f, DoorT - DoorSlab), "SteelHammer", true, 0.002f);
            // подвижные половины петель: «ухо» на лицевой стороне двери + цилиндр на оси
            // клин: круглый нос на оси, сужается к двери (65 мм), у двери приварен к накладке
            var hz7 = new Vector2[17];
            for (int k = 0; k <= 14; k++)
            {
                float ha = Mathf.PI / 2f + 207.8f * Mathf.Deg2Rad * k / 14f;                 // от тыльной касательной через нос к передней
                hz7[k] = new Vector2(Mathf.Sin(ha) * HingeR, -Mathf.Cos(ha) * HingeR);   // (z, −x)
            }
            hz7[15] = new Vector2(0.0078f, -0.0425f); hz7[16] = new Vector2(0.0125f, -0.0425f);
            foreach (float ht in HingeTops)
            {
                float y = ht - DoorCY - HingeWedgeH / 2f;
                MeshObj(t, "HingeWedge", AdmMeshKit.Prism("hinge_wedge184", hz7, HingeWedgeH, 0.0012f), new Vector3(0, y, 0), Quaternion.Euler(0, 0, 90), "Steel", true);
                Cyl(t, "HingeNose", new Vector3(0, y, 0), new Vector3(2f * HingeR + 0.0002f, HingeWedgeH - 0.0026f, 2f * HingeR + 0.0002f), "Steel");
                {   // валик сварки по верху и по торцу клина (v5_front_printer_receipt крупно: неровная блестящая кромка)
                    float ht2 = HingeWedgeH / 2f; var wp = new List<Vector3>();
                    for (int k = 0; k <= 9; k++) wp.Add(new Vector3(Mathf.Lerp(x0 + 0.0005f, 0.0415f, k / 9f), ht2 + 0.0006f + 0.0003f * Mathf.Sin(k * 2.4f), HingeZ - 0.0002f));
                    wp.Add(new Vector3(0.0434f, ht2 - 0.0008f, HingeZ - 0.0002f));
                    for (int k = 0; k <= 9; k++) wp.Add(new Vector3(0.0438f + 0.0003f * Mathf.Sin(k * 2.1f), Mathf.Lerp(ht2 - 0.0035f, -ht2 + 0.0004f, k / 9f), HingeZ - 0.0002f));
                    MeshObj(t, "HingeWeld", AdmMeshKit.Tube("hinge_weld184", wp.ToArray(), 0.0021f, 8, 3), new Vector3(0, y, 0), Quaternion.identity, "Steel", false);
                }
            }
            // ригели: 4 на кромке замка, 2 сверху. Положение задаёт RigelDriver: заперто — выдвинуты, отперто — внутри двери
            var drv = door.AddComponent<RigelDriver>();
            drv.door = dc;
            var rig = new System.Collections.Generic.List<Transform>();
            var ret = new System.Collections.Generic.List<Vector3>();
            var ext = new System.Collections.Generic.List<Vector3>();
            float zr = zf + RigelZ;
            for (int i = 0; i < 4; i++)
            {
                float y = RigelY[i] - h / 2f;
                // ригель Ø22 × 30 мм: отперто — целиком в торце, заперто — выходит на 14 мм
                // отперто — торец ригеля на линии кромки наружного листа, из кожуха выступает ≈20 мм (оба фото)
                // ригель 45 мм: торец как прежде, а хвост и выдвинутым остаётся в коробе (не «парит»)
                var r = Rigel(t, "Rigel_Side" + i, new Vector3(x0 + w - 0.0225f, y, zr), Vector3.right);
                rig.Add(r.transform); ret.Add(new Vector3(x0 + w - 0.0225f, y, zr)); ext.Add(new Vector3(x0 + w - 0.0105f, y, zr));
            }
            for (int i = 0; i < 2; i++)
            {
                float x = x0 + RigelTopX[i];
                // верхние выходят на 10 мм: при открытой двери не задевают принтер (низ принтера ≈12 мм над дверью)
                var r = Rigel(t, "Rigel_Top" + i, new Vector3(x, h / 2f - 0.0245f, zr), Vector3.up);
                rig.Add(r.transform); ret.Add(new Vector3(x, h / 2f - 0.0245f, zr)); ext.Add(new Vector3(x, h / 2f - 0.0135f, zr));
            }
            // ригельная планка (под кожухом, справа вверху): поднимается вместе с ригелями и нажимает лапку датчика замка
            {
                float bx0 = cx + 0.04f, bx1 = x0 + w - 0.03f;
                var barPos = new Vector3((bx0 + bx1) / 2f, h / 2f - 0.06f, zb + 0.008f);
                var bar = Box(t, "RigelBar", barPos, new Vector3(bx1 - bx0, 0.012f, 0.004f), "Beige", false, 0.001f);
                rig.Add(bar.transform); ret.Add(barPos); ext.Add(barPos + new Vector3(0, 0.0035f, 0));
            }
            drv.rigels = rig.ToArray(); drv.retracted = ret.ToArray(); drv.extended = ext.ToArray();
            // наклейки
            Decal(t, "QrSticker", new Vector3(0.1048f - HingeX, 0.4298f - DoorCY, zf - 0.0005f), new Vector2(0.0614f, 0.0992f), "T_QrVer5", null, true);

            // Клавиатура электронного замка PROMET PS 310/E31 — по рис. 1.1 «Краткого руководства» на замок и фото заказчика:
            // 1 — клавиатура 4×3 (1–9, On, 0, Enter: серебристые колпачки с буквами), 2 — складная поворотная рукоятка
            // (хромированное кольцо, шарниры строго слева и справа), 3 — индикатор зелёный [G] слева от 2-го ряда,
            // 4 — красный [R] справа от 2-го ряда, 5 — дуговая крышка разъёма резервного питания вверху; внизу шильдик.
            // Центр ≈299 мм от левого края корпуса, высота ≈271 мм; Ø рукоятки ≈88 мм, Ø лица ≈70 мм.
            // Контуры — Рис. 1.1 руководства PS 310/E31 (tools/panels/lock_geom.py), размер и глубины — по двум фото v5: чертёж ложится на них
            // с ошибкой 0,8 px. Кольцо Ø100 мм, лицо кольца — конус (11,9 → 16,4 мм от дверцы), нижняя половина — откидная рукоятка.
            var kp = Node("safe_keypad", t, new Vector3(0.0583f + hw - HingeX, 0.2718f - DoorCY, zf));
            var kt = kp.transform;
            Cyl(kt, "BaseRubber", new Vector3(0, 0, -0.0018f), new Vector3(0.1008f, 0.0036f, 0.1008f), "Steel", Quaternion.Euler(90, 0, 0));   // чёрное основание вровень с кольцом (safe_keypad_closeup)
            // поворотное кольцо: верхняя половина — на корпусе, нижняя — скоба на шарнире (ось по горизонтали через центр, 7,5 мм от дверцы)
            var lring = Group(kt, "LockRing");
            MeshObj(lring, "RingUpper", AdmMeshKit.Data("lock_ring9", AdmPanelData.LockRingV, AdmPanelData.LockRingN, AdmPanelData.LockRingT), Vector3.zero, Quaternion.identity, "LockChrome", true);
            MeshObj(lring, "RingSide", AdmMeshKit.ArcBand("lock_side127", 0.05008f, -0.0039f, -0.0113f, 7f, 173f, 72), Vector3.zero, Quaternion.identity, "ChromeDark", false);   // боковина верхней половины тёмная, лицо — светлое (safe_keypad_closeup)
            var bailGo = Node("safe_handle", lring, new Vector3(0, 0, -0.0075f));
            MeshObj(bailGo.transform, "Bail", AdmMeshKit.Data("lock_bail9", AdmPanelData.LockBailV, AdmPanelData.LockBailN, AdmPanelData.LockBailT), Vector3.zero, Quaternion.identity, "LockChrome", true);
            var bc = bailGo.GetComponent<AdmComponent>();
            bc.motion = MotionKind.Hinge; bc.axis = Vector3.right; bc.amount = 80f;
            foreach (float sx in new[] { -1f, 1f })     // ось шарнира в разрезе кольца
                Cyl(lring, "RingPin", new Vector3(sx * 0.0457f, 0, -0.0075f), new Vector3(0.0022f, 0.0030f, 0.0022f), "LockChrome", Quaternion.Euler(0, 0, 90));
            var rdv = t.GetComponent<RigelDriver>(); rdv.ring = lring; rdv.bail = bc;
            Cyl(kt, "Face", new Vector3(0, 0, -0.0080f), new Vector3(0.0838f, 0.0080f, 0.0838f), "Void", Quaternion.Euler(90, 0, 0));
            Decal(kt, "FacePrint", new Vector3(0, 0, -0.0122f), new Vector2(0.0836f, 0.0836f), "T_LockFace", null, true);
            MeshObj(kt, "Frame", AdmMeshKit.Data("lock_frame9", AdmPanelData.LockFrameV, AdmPanelData.LockFrameN, AdmPanelData.LockFrameT), Vector3.zero, Quaternion.identity, "LockChrome", false);
            {
                const float cone = 0.0039f / 0.0067f;                      // подъём лица кольца внутрь (lock_geom.dc)
                float ConeZ(float r) => -0.0122f - (0.0494f - r) * cone;
                Quaternion ConeRot(float x, float y)                       // лицом по нормали конуса, верх — наружу
                {
                    var rad = new Vector3(x, y, 0).normalized; float a = Mathf.Atan(cone);
                    var nrm = rad * Mathf.Sin(a) + Vector3.back * Mathf.Cos(a);
                    return Quaternion.LookRotation(-nrm, Vector3.ProjectOnPlane(rad, nrm));
                }
                // рельеф «OPEN ▶» слева вверху (фото в сервисной инструкции на замок)
                for (int i = 0; i < 5; i++)
                {
                    float a = (147.5f - i * 6.4f) * Mathf.Deg2Rad, r = 0.0458f;   // место — по v5_front_printer_receipt; в сервисной инструкции кольцо снято повёрнутым на ≈20°
                    var q = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
                    Decal(lring, "RingOpen", new Vector3(q.x, q.y, ConeZ(r)) + ConeRot(q.x, q.y) * Vector3.back * 0.0003f, new Vector2(0.0050f, 0.0050f), "T_LockOpen" + i, ConeRot(q.x, q.y), true);
                }
            }
            Cyl(kt, "Led_G", new Vector3(-0.0322f, 0.0086f, -0.0124f), new Vector3(0.0026f, 0.0006f, 0.0026f), "LedOffG", Quaternion.Euler(90, 0, 0));
            Cyl(kt, "Led_R", new Vector3(0.0319f, 0.0088f, -0.0124f), new Vector3(0.0026f, 0.0006f, 0.0026f), "LedOffR", Quaternion.Euler(90, 0, 0));
            string[] keyNames = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "On", "0", "Enter" };
            float[][] kv = { AdmPanelData.LockKey1V, AdmPanelData.LockKey2V, AdmPanelData.LockKey3V, AdmPanelData.LockKey4V, AdmPanelData.LockKey5V, AdmPanelData.LockKey6V, AdmPanelData.LockKey7V, AdmPanelData.LockKey8V, AdmPanelData.LockKey9V, AdmPanelData.LockKeyOnV, AdmPanelData.LockKey0V, AdmPanelData.LockKeyEnterV };
            float[][] kn = { AdmPanelData.LockKey1N, AdmPanelData.LockKey2N, AdmPanelData.LockKey3N, AdmPanelData.LockKey4N, AdmPanelData.LockKey5N, AdmPanelData.LockKey6N, AdmPanelData.LockKey7N, AdmPanelData.LockKey8N, AdmPanelData.LockKey9N, AdmPanelData.LockKeyOnN, AdmPanelData.LockKey0N, AdmPanelData.LockKeyEnterN };
            int[][] kidx = { AdmPanelData.LockKey1T, AdmPanelData.LockKey2T, AdmPanelData.LockKey3T, AdmPanelData.LockKey4T, AdmPanelData.LockKey5T, AdmPanelData.LockKey6T, AdmPanelData.LockKey7T, AdmPanelData.LockKey8T, AdmPanelData.LockKey9T, AdmPanelData.LockKeyOnT, AdmPanelData.LockKey0T, AdmPanelData.LockKeyEnterT };
            float[] kcx = { -0.01915f, 0f, 0.01902f }, kcy = { 0.01908f, 0.00706f, -0.00490f, -0.01692f };
            for (int i = 0; i < 12; i++)
            {
                var kpos = new Vector3(kcx[i % 3], kcy[i / 3], -0.0136f);
                MeshObj(kt, "Key_" + keyNames[i], AdmMeshKit.Data("lock_key9_" + keyNames[i], kv[i], kn[i], kidx[i]), kpos, Quaternion.identity, "KeySilver", false);
                Decal(kt, "KeyLabel_" + keyNames[i], kpos + new Vector3(0, 0, -0.0001f), new Vector2(0.0170f, 0.0110f), "T_LockKey_" + keyNames[i], null, true);
            }

            // внутри двери: замок PS310 с «Кроной», плата шифрования (позиции относительно центра замка)
            float lx = kp.transform.localPosition.x, ly = kp.transform.localPosition.y;
            var lk = Node("safe_lock", t, new Vector3(lx - 0.02f, ly + 0.04f, zb + 0.013f));
            Box(lk.transform, "LockBody", Vector3.zero, new Vector3(0.14f, 0.075f, 0.022f), "Zinc", true, 0.003f);
            Box(lk.transform, "Rod_Top", new Vector3(-0.02f, 0.10f, -0.005f), new Vector3(0.24f, 0.02f, 0.006f), "Beige");
            Box(lk.transform, "Rod_Bottom", new Vector3(-0.02f, -0.12f, -0.005f), new Vector3(0.24f, 0.02f, 0.006f), "Beige");
            // «Крона» — в отсеке замка под лючком кожуха (пластина 46×109 мм на винте и барашке), без снятия кожуха (Manual_lock_keyboard, п. 2–3)
            var kr = Node("krona", t, new Vector3(x0 + 0.166f, 0.262f - h / 2f, zb + 0.022f));
            kr.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0, 0.12f);
            Box(kr.transform, "Battery", Vector3.zero, new Vector3(0.026f, 0.048f, 0.017f), "Cyan", true, 0.002f);
            Box(kr.transform, "Snap", new Vector3(0, 0.027f, 0), new Vector3(0.018f, 0.006f, 0.01f), "Rubber");
            // датчик замка (заказчик): правый верхний угол под кожухом, лапкой вниз; при запирании ригельная планка
            // поднимается и нажимает лапку. Лапка — 1,5 мм над планкой в отпертом положении.
            if (_sensLock != null)
            {
                _sensLock.transform.SetParent(t, false);
                _sensLock.transform.localPosition = new Vector3(x0 + w - 0.045f, h / 2f - 0.06f + 0.006f + 0.0015f + 0.0072f, zb + 0.008f);
                _sensLock.transform.localRotation = Quaternion.Euler(0, 0, 180f);
            }
            var enc = Node("encryption_board", t, new Vector3(x0 + 0.350f, 0.240f - h / 2f, zb + 0.01f));
            Box(enc.transform, "PCB", Vector3.zero, new Vector3(0.0435f, 0.0435f, 0.0016f), "PcbBlack");
            Box(enc.transform, "XpKeylock", new Vector3(0.0185f, 0.0055f, 0.0040f), new Vector3(0.0090f, 0.0175f, 0.0064f), "White", false, 0.0004f);      // T-07210; вид изнутри: левый край фото — к кромке замка
            Box(enc.transform, "XpUart", new Vector3(0.0180f, -0.0155f, 0.0040f), new Vector3(0.0120f, 0.0100f, 0.0064f), "White", false, 0.0004f);
            Box(enc.transform, "XpKeyboard", new Vector3(-0.0170f, 0.0095f, 0.0040f), new Vector3(0.0062f, 0.0135f, 0.0064f), "White", false, 0.0004f);
            Box(enc.transform, "XpProg", new Vector3(0.0070f, 0.0190f, 0.0030f), new Vector3(0.0115f, 0.0042f, 0.0044f), "White", false, 0.0004f);
            Box(enc.transform, "Mcu", new Vector3(-0.0020f, 0.0040f, 0.0014f), new Vector3(0.0065f, 0.0044f, 0.0012f), "PlasticDark", false, 0.0002f);

            // Кожух двери — по двум фото вместе (safe_door_bolts, v5_safe_open_door_bolts; расхождение 1–3 мм). Координаты DP(x, y, z) в мм:
            // x — от кромки листа у петель, y — от низа двери, z — от внутренней плоскости листа внутрь сейфа. Лицо кожуха z = 48,6.
            const float FaceZ = 48.6f;
            const float X0 = 68f, X1 = 410f, Y0 = 16f, Y1 = 469f, NX0 = 314f, NX1 = 341f, NY0 = 392f;   // кожух и ниша концевика вверху
            var cov = Node("door_cover", t, new Vector3(x0 + (X0 + X1) / 2000f, (Y0 + Y1) / 2000f - h / 2f, zb));
            cov.GetComponent<AdmComponent>().removedOffset = new Vector3(0.0f, -0.05f, 0.32f);
            var ct = cov.transform;
            Vector3 DP(float px, float py, float pz) => new Vector3((px - (X0 + X1) / 2f) * 0.001f, (py - (Y0 + Y1) / 2f) * 0.001f, pz * 0.001f + DoorSlab - DoorT);
            GameObject Sheet(string n, float xa, float xb, float ya, float yb, float za, float zb2, bool col) =>
                Box(ct, n, DP((xa + xb) / 2f, (ya + yb) / 2f, (za + zb2) / 2f), new Vector3(xb - xa, yb - ya, zb2 - za) * 0.001f, "SteelHammer", col, 0f);
            const float St = 1.5f, Zi = 14.6f;   // лист кожуха; борта — до основания
            // листы внутри, снаружи — цельная гнутая оболочка с радиусом 3 мм (safe_door_bolts: у кожуха мягкие гнутые кромки, стыков листов не видно)
            const float Gi = 0.4f;
            Sheet("CoverFace_Hinge", X0 + Gi, NX0, Y0 + Gi, Y1 - Gi, FaceZ - St - 2f, FaceZ - 2f - Gi, true);
            Sheet("CoverFace_Lock", NX1, X1 - Gi, Y0 + Gi, Y1 - Gi, FaceZ - St - 2f, FaceZ - 2f - Gi, true);
            Sheet("CoverFace_Under", NX0 - 0.6f, NX1 + 0.6f, Y0 + Gi, NY0, FaceZ - St - 2f, FaceZ - 2f - Gi, true);
            Sheet("CoverSide_L", X0 + Gi, X0 + St, Y0 + 3f, Y1 - 3f, Zi, FaceZ - 3f, false);
            Sheet("CoverSide_R", X1 - St, X1 - Gi, Y0 + 3f, Y1 - 3f, Zi, FaceZ - 3f, false);
            Sheet("CoverSide_B", X0 + 3f, X1 - 3f, Y0 + Gi, Y0 + St, Zi, FaceZ - 3f, false);
            Sheet("CoverSide_T1", X0 + 3f, NX0, Y1 - St, Y1 - Gi, Zi, FaceZ - 3f, false);
            Sheet("CoverSide_T2", NX1, X1 - 3f, Y1 - St, Y1 - Gi, Zi, FaceZ - 3f, false);
            {
                Vector2 V(float px, float py) => new Vector2(px - (X0 + X1) / 2f, py - (Y0 + Y1) / 2f) * 0.001f;
                MeshObj(ct, "CoverShell", AdmMeshKit.Shell("door_cover130", new[] { V(X0, Y0), V(X1, Y0), V(X1, Y1), V(NX1, Y1), V(NX1, NY0), V(NX0, NY0), V(NX0, Y1), V(X0, Y1) },
                    new[] { true, true, true, false, false, false, true, false }, 0.0030f, (FaceZ - 0.3f) * 0.001f), new Vector3(0, 0, FaceZ * 0.001f + DoorSlab - DoorT), Quaternion.identity, "DoorCoat", false);
                // приданная к двери полоса у петель: лист на 0,7 мм ниже кожуха, между ними видна прямая линия стыка; на ней скоба гофры и три винта, в неё же
                // упирается толкатель датчика двери (safe_open_no_bag, v5_safe_open_door_bolts, safe_door_bolts вместе: винты на глубине 46 мм, стык в 68 мм от кромки)
                const float H0 = 7.5f, HzF = 47.9f;
                MeshObj(t, "HingeStrip", AdmMeshKit.Shell("door_strip130", new[] { V(H0, Y0), V(X0 - 0.2f, Y0), V(X0 - 0.2f, Y1), V(H0, Y1) }, new[] { true, false, true, true }, 0.0030f, (HzF - 0.3f) * 0.001f),
                    new Vector3(x0 + (X0 + X1) / 2000f, (Y0 + Y1) / 2000f - h / 2f, zf + DoorSlab + HzF * 0.001f), Quaternion.identity, "DoorCoat", true);
                // левая кромка кожуха — ребро 1 мм, ловит свет: на фото вдоль стыка светлая линия
                Box(ct, "CoverEdge", DP(X0 + 0.3f, (Y0 + Y1) / 2f, FaceZ - 0.35f), new Vector3(0.0012f, (Y1 - Y0 - 7f) * 0.001f, 0.0012f), "DoorCoat", false, 0.0005f);
                foreach (float vy in new[] { 435f, 232f, 36f })
                    Cyl(t, "StripScrew", new Vector3(x0 + 0.0175f, vy * 0.001f - h / 2f, zf + DoorSlab + (HzF + 0.8f) * 0.001f), new Vector3(0.0058f, 0.0018f, 0.0058f), "Zinc", Quaternion.Euler(90, 0, 0));
            }
            // вырез вверху у кромки замка закрыт скобой концевика почти вровень с кожухом: вокруг неё щель 1,2 мм, сверху прорезь с двумя болтами скобы;
            // белый концевик стоит на скобе у правого края, под ним 26 мм чёрной пластины (v5_safe_open_door_bolts, safe_door_bolts)
            const float NZ = 45.8f;
            Sheet("NicheFloor", NX0 + 1.2f, NX1 - 1.2f, NY0 + 1.2f, Y1 - 1.0f, NZ - St, NZ, false).GetComponent<Renderer>().sharedMaterial = Mat("DoorCoat");
            Sheet("NicheGap", NX0, NX1, NY0, Y1 - 1.5f, NZ - 9f, NZ - 8f, false).GetComponent<Renderer>().sharedMaterial = Mat("DoorCoat");
            Sheet("NicheTop", NX0, NX1, Y1 - St, Y1 - 0.2f, Zi, 41f, false).GetComponent<Renderer>().sharedMaterial = Mat("DoorCoat");
            Box(ct, "NicheTopSlot", DP(328f, Y1 + 0.1f, 27f), new Vector3(0.0074f, 0.0003f, 0.0270f), "Void", false, 0f);
            foreach (float bz in new[] { 19.5f, 34f })
            {
                Cyl(ct, "SensorBolt", DP(328f, Y1 + 2.9f, bz), new Vector3(0.0062f, 0.0050f, 0.0062f), "Zinc");
                Cyl(ct, "SensorBoltWasher", DP(328f, Y1 + 0.5f, bz), new Vector3(0.0088f, 0.0008f, 0.0088f), "Zinc");
                Cyl(ct, "SensorBoltHex", DP(328f, Y1 + 5.45f, bz), new Vector3(0.0032f, 0.0002f, 0.0032f), "Void");
            }
            {
                // KBM-1 (каталог ЗИП T-06568, с виду как KDN-1): фланец 43×16,5 мм, корпус 34 мм, толкатель 18 мм — это датчик створки мешка
                _sensShutter.transform.SetParent(ct, false); _sensShutter.transform.localPosition = DP(330.3f, 439f, FaceZ); _sensShutter.transform.localRotation = Quaternion.identity;
                _sensShutter.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0, 0.1200f);
                var sb = _sensShutter.transform;
                Box(sb, "DoorSwitchPlate", new Vector3(0, 0, -0.0012f), new Vector3(0.0165f, 0.0430f, 0.0016f), "White", true, 0.0004f);
                Box(sb, "DoorSwitchBody", new Vector3(0, 0, -0.0110f), new Vector3(0.0145f, 0.0340f, 0.0185f), "White", false, 0.0010f);
                var pin = AdmMeshKit.Lathe("door_switch_pin119", new[] { new Vector2(0.0049f, 0f), new Vector2(0.0049f, -0.0040f), new Vector2(0.0036f, -0.0046f), new Vector2(0.0036f, -0.0150f), new Vector2(0.0030f, -0.0168f), new Vector2(0.0016f, -0.0179f), new Vector2(0.0001f, -0.0182f) }, 28);
                MeshObj(sb, "DoorSwitchPin", pin, new Vector3(0, 0.0045f, -0.0004f), Quaternion.Euler(0, 180, 0), "White", true);
            }
            // лючок батарейки 46×109 мм: пластина на винте внизу и накатанном барашке вверху, наклейка 38×69
            Box(ct, "HatchPlate", DP(172f, 255.5f, FaceZ + 0.6f), new Vector3(0.0460f, 0.1090f, 0.0012f), "SteelHammer", false, 0.0004f);
            Decal(ct, "HatchLabel", DP(170.5f, 255.5f, FaceZ + 1.4f), new Vector2(0.0380f, 0.0690f), "T_HatchLabel", Quaternion.Euler(0, 180, 0));
            Cyl(ct, "HatchKnobNeck", DP(172f, 299f, FaceZ + 5.2f), new Vector3(0.0062f, 0.0080f, 0.0062f), "ChromeDark", Quaternion.Euler(90, 0, 0));
            Cyl(ct, "HatchKnob", DP(172f, 299f, FaceZ + 12.2f), new Vector3(0.0096f, 0.0070f, 0.0096f), "ChromeDark", Quaternion.Euler(90, 0, 0));   // накатная головка тёмная, как и ножка (safe_door_bolts крупно)
            Cyl(ct, "HatchScrew", DP(172.5f, 210f, FaceZ + 2.2f), new Vector3(0.0064f, 0.0022f, 0.0064f), "Zinc", Quaternion.Euler(90, 0, 0));
            // четыре винта у петель и место хранения стопорного винта внизу у кромки замка
            foreach (float vy in new[] { 418f, 293f, 171f, 48f })
                Cyl(ct, "CoverScrew", DP(80f, vy, FaceZ + 1.1f), new Vector3(0.0072f, 0.0022f, 0.0072f), "Zinc", Quaternion.Euler(90, 0, 0));
            Cyl(ct, "StopScrewStored", DP(388f, 29f, FaceZ + 2.2f), new Vector3(0.0088f, 0.0044f, 0.0088f), "Zinc", Quaternion.Euler(90, 0, 0));
            Cyl(ct, "StopScrewSocket", DP(388f, 29f, FaceZ + 4.45f), new Vector3(0.0044f, 0.0002f, 0.0044f), "Void", Quaternion.Euler(90, 0, 0));
            Decal(ct, "StopStoreLabel", DP(351f, 45f, FaceZ + 0.4f), new Vector2(0.0880f, 0.0180f), "T_StopStore", Quaternion.Euler(0, 180, 0));
            // табличка сейфа 103×50 мм и зелёная метка ОТК на её углу
            Decal(ct, "InfoLabel", DP(253.5f, 434f, FaceZ + 0.4f), new Vector2(0.1030f, 0.0500f), "T_InfoLabel", Quaternion.Euler(0, 180, 0));
            Cyl(ct, "OtkMark", DP(202.5f, 411f, FaceZ + 0.6f), new Vector3(0.0100f, 0.0002f, 0.0100f), "Hologram", Quaternion.Euler(90, 0, 0));
            // торец со стороны замка: отверстия ригелей, два винта, гнездо стопорного винта и наклейка к нему
            foreach (float ry in RigelY)
                Cyl(ct, "RigelHole", DP(X1 + 0.1f, ry * 1000f, 30f), new Vector3(0.0250f, 0.0003f, 0.0250f), "Void", Quaternion.Euler(0, 0, 90));
            foreach (float rx in RigelTopX)
                Cyl(ct, "RigelHole", DP(rx * 1000f, Y1 + 0.1f, 30f), new Vector3(0.0250f, 0.0003f, 0.0250f), "Void");
            foreach (float vy in new[] { 361f, 120.5f })
                PanScrew(ct, "SideBolt", DP(X1 + 0.1f, vy, 30f), 0.0076f, vy, Quaternion.Euler(0, 0, -90));   // винты под крест (safe_door_bolts крупно)
            Cyl(ct, "StopHole", DP(X1 + 0.15f, 243f, 37f), new Vector3(0.0110f, 0.0004f, 0.0110f), "Void", Quaternion.Euler(0, 0, 90));
            Cyl(ct, "StopHoleThread", DP(X1 + 0.2f, 243f, 37f), new Vector3(0.0062f, 0.0005f, 0.0062f), "Zinc", Quaternion.Euler(0, 0, 90));
            Cyl(ct, "StopHoleBore", DP(X1 + 0.25f, 243f, 37f), new Vector3(0.0044f, 0.0006f, 0.0044f), "Void", Quaternion.Euler(0, 0, 90));
            Decal(ct, "StopEdgeLabel", DP(X1 + 0.4f, 236.5f, 16.4f), new Vector2(0.0670f, 0.0175f), "T_StopEdge", Quaternion.LookRotation(Vector3.left, Vector3.back));
            Cyl(ct, "TopEndScrew", DP(81.5f, Y1 + 0.8f, 18f), new Vector3(0.0050f, 0.0016f, 0.0050f), "Zinc");
            // скоба с втулкой на полосе у петель, у самого стыка с кожухом: из неё выходит гофра с кабелем к стенке сейфа (v5_safe_bag_box)
            var clip = Group(t, "ConduitClip"); clip.localPosition = new Vector3(x0 + 0.0500f, 0.3895f - h / 2f, zf + DoorSlab + 0.0502f); clip.localRotation = Quaternion.Euler(0, 0, 20f);
            // каталог ЗИП T-06802: домик 28×28 мм, острым концом от петель, посередине полукруглый канал Ø11 мм, два винта через 19 мм
            MeshObj(clip, "ClipPlate", AdmMeshKit.Prism("cable_clip120", new[] { new Vector2(-0.0140f, -0.0140f), new Vector2(0.0040f, -0.0140f), new Vector2(0.0140f, -0.0040f), new Vector2(0.0140f, 0.0040f), new Vector2(0.0040f, 0.0140f), new Vector2(-0.0140f, 0.0140f) }, 0.0045f, 0.0006f),
                new Vector3(0, 0, 0.0008f), Quaternion.Euler(0, 90, 0), "PlasticBlack", false);
            foreach (float scy in new[] { -0.0095f, 0.0095f })
                Cyl(clip, "ClipScrew", new Vector3(-0.0045f, scy, 0.0032f), new Vector3(0.0056f, 0.0014f, 0.0056f), "Zinc", Quaternion.Euler(90, 0, 0));
            Cyl(clip, "ClipBush", new Vector3(-0.0010f, 0, 0.0030f), new Vector3(0.0125f, 0.0260f, 0.0125f), "PlasticBlack", Quaternion.Euler(0, 0, 90));
        }

        // Профиль лицевых панелей v5 — по эталонному аппарату (видео 22.12 и фото сверху 22.12: дисплейная часть и сервисная
        // панель сверху — плоский верх лишь ≈31 мм, остальное — наклонная грань; фронтальное фото v5: вертикальный пояс ≈60 мм,
        // губа кармана ≈0,63 пояса, клавиатура во всю высоту пояса). Грань ≈41,5° от вертикали от пояса до верха, переход к
        // верху скруглён; низ грани — фаска 3 мм. (Прежние 47 мм пояса и 21° грани не совпадали ни с фото, ни с видео.)
        // грань панелей: от верха пояса (69,4 мм) под 56° от вертикали до верха (фото v5, panel_geom.py)
        const float BeltH = 0.0694f, SlopeDeg = 57.32f;
        static Vector3 SlopeAt(float x, float v, float up = 0f)
        {
            float a = SlopeDeg * Mathf.Deg2Rad;
            return new Vector3(x, BeltH + v * Mathf.Cos(a) + up * Mathf.Sin(a), HeadFront + v * Mathf.Sin(a) - up * Mathf.Cos(a));
        }

        // вырез в дне головы и потолке сейфа под нижнюю часть каретки пьедестала: по нему купюры падают в мешок, сбоку видны нижние шестерни
        // (v5_validator_pos_sensor_chains, фото 1: чёрная полоса слева от каретки и за ней)
        const float PedAxisX = HeadW / 2f - ValW + ValAxisU + 0.0022f, PedHoleX0 = PedAxisX - 0.0690f, PedHoleX1 = PedAxisX + 0.0600f, PedHoleZ0 = -0.1065f, PedHoleZ1 = -0.0330f;
        /// <summary>
        /// Каретка пьедестала под лотком, её шестерни и датчик ADM END PLATE. Купюра идёт сверху вниз по щели между двумя половинами:
        /// задняя — приводные валы с резиновыми роликами, передняя — мелкая рамка с прижимными роликами. Размеры сняты с v5_pedestal_gears_side (камера
        /// решена по осям шестерён, ошибка 1–3 мм): эта каретка — с двумя рядами роликов. Форма деталей, которых там не видно: перед — T-06264, нижний
        /// торец — T-06697, датчик — T-06784, зад — T-07002. Мм в осях каретки: x — поперёк, y — вверх, z — назад.
        /// </summary>
        static void BuildCarriageLower(Transform ped, Transform carriage)
        {
            // лоток растянут по длине на 5 % (подгонка по винтам); каретка снята с фото в настоящих пропорциях — растяжение здесь снимается
            var car = Group(carriage, "CarriageLower"); car.localScale = new Vector3(1f, 1f, 1f / 1.05f);
            var top = Group(ped, "GearsTop"); top.localPosition = new Vector3(0f, 0f, 0.1094f); top.localScale = new Vector3(1f, 1f, 1f / 1.05f);
            void C(string n, float xa, float xb, float ya, float yb, float za, float zb, string m, float r, bool col) => Box(car, n, new Vector3((xa + xb) * 0.0005f, (ya + yb) * 0.0005f, (za + zb) * 0.0005f), new Vector3((xb - xa) * 0.001f, (yb - ya) * 0.001f, (zb - za) * 0.001f), m, col, r);
            void X(string n, float x, float len, float y, float z, float dia, string m) => Cyl(car, n, new Vector3(x * 0.001f, y * 0.001f, z * 0.001f), new Vector3(dia * 0.001f, len * 0.001f, dia * 0.001f), m, Quaternion.Euler(0, 0, 90));
            void Z(string n, float x, float y, float za, float zb, float dia, string m) => Cyl(car, n, new Vector3(x * 0.001f, y * 0.001f, (za + zb) * 0.0005f), new Vector3(dia * 0.001f, (zb - za) * 0.001f, dia * 0.001f), m, Quaternion.Euler(90, 0, 0));
            const float RowA = -13.8f, RowB = -32.1f, RowAz = 5.5f, RowBz = 4.6f;   // оси приводных валов — на них средняя и зелёная шестерни

            // щёки: край к мешку скошен, задний угол скруглён. Правая — целая; левая сложена из трёх частей, в стыках — два вытянутых окна в ободках
            var edgeLow = new[] { new Vector2(0.2f, -41.4f), new Vector2(2.6f, -41.3f), new Vector2(8.2f, -40.4f), new Vector2(11.5f, -39.5f), new Vector2(15f, -38.2f), new Vector2(18.1f, -36.9f), new Vector2(21.3f, -35.6f), new Vector2(23.1f, -34.7f), new Vector2(23.9f, -33.6f), new Vector2(24.3f, -32f) };
            var whole = new List<Vector2>(); foreach (var q in edgeLow) whole.Add(q * 0.001f);
            foreach (var q in new[] { new Vector2(24.8f, -14.2f), new Vector2(24.8f, -9.5f), new Vector2(17f, -6.5f), new Vector2(12.5f, -4.2f), new Vector2(0.2f, -4.2f) }) whole.Add(q * 0.001f);
            MeshObj(car, "CheekR", AdmMeshKit.Plate("car_cheek_r180", whole.ToArray(), 0.0020f, 'x'), new Vector3(0.0490f, 0, 0), Quaternion.identity, "PlasticBlack", false);
            const float SlA = -14.2f, SlB = -32.0f, SlR = 2.3f, SlLo = 12.0f, SlHi = 17.4f;   // окна: середина по y, полуширина, центры закруглений по z
            void Notch(List<Vector2> to, float yc, float side, bool up)
            {   // половина вытянутого окна: side = +1 — верхняя (по y) половина, up — обход от малых z к большим
                var nt = new List<Vector2>();
                for (int i = 0; i <= 6; i++) { float a = i * 15f * Mathf.Deg2Rad; nt.Add(new Vector2(SlLo - SlR * Mathf.Cos(a), yc + side * SlR * Mathf.Sin(a)) * 0.001f); }
                for (int i = 0; i <= 6; i++) { float a = i * 15f * Mathf.Deg2Rad; nt.Add(new Vector2(SlHi + SlR * Mathf.Sin(a), yc + side * SlR * Mathf.Cos(a)) * 0.001f); }
                if (!up) nt.Reverse();
                to.AddRange(nt);
            }
            var c1 = new List<Vector2>(); foreach (var q in edgeLow) c1.Add(q * 0.001f); Notch(c1, SlB, -1f, false); c1.Add(new Vector2(0.0002f, SlB * 0.001f));
            var c2 = new List<Vector2> { new Vector2(0.0002f, SlB * 0.001f) }; Notch(c2, SlB, 1f, true); c2.Add(new Vector2(0.0243f, SlB * 0.001f)); c2.Add(new Vector2(0.0248f, SlA * 0.001f)); Notch(c2, SlA, -1f, false); c2.Add(new Vector2(0.0002f, SlA * 0.001f));
            var c3 = new List<Vector2> { new Vector2(0.0002f, SlA * 0.001f) }; Notch(c3, SlA, 1f, true); c3.Add(new Vector2(0.0248f, SlA * 0.001f)); foreach (var q in new[] { new Vector2(24.8f, -9.5f), new Vector2(17f, -6.5f), new Vector2(12.5f, -4.2f), new Vector2(0.2f, -4.2f) }) c3.Add(q * 0.001f);
            foreach (var (ck, cc) in new[] { ("a", c1), ("b", c2), ("c", c3) }) MeshObj(car, "CheekL", AdmMeshKit.Plate("car_cheek_l180" + ck, cc.ToArray(), 0.0020f, 'x'), new Vector3(-0.0490f, 0, 0), Quaternion.identity, "PlasticBlack", false);
            foreach (float yc in new[] { SlA, SlB })
            {
                var rim = new List<Vector3>();
                for (int i = 0; i <= 24; i++) { float a = i * 15f * Mathf.Deg2Rad; rim.Add(new Vector3(-0.0502f, (yc + 2.75f * Mathf.Sin(a)) * 0.001f, ((Mathf.Cos(a) > 0.001f ? SlHi : SlLo) + 2.75f * Mathf.Cos(a)) * 0.001f)); }
                MeshObj(car, "CheekRim", AdmMeshKit.Tube(yc > -20f ? "car_rim180a" : "car_rim180b", rim.ToArray(), 0.0006f, 8, 2), Vector3.zero, Quaternion.identity, "PlasticBlack", false);
            }

            // задняя половина: стенка щели, полки, валы с роликами
            C("GuideRear", -44f, 48f, -38f, -4.4f, 0.2f, 1.8f, "PlasticBlack", 0.0002f, true);
            C("RearTop", -48f, 48f, -6.2f, -4.2f, 1.6f, 12.4f, "PlasticBlack", 0.0003f, false);
            foreach (float rbx in new[] { -33f, 0.3f, 33f }) C("RearRib", rbx - 0.6f, rbx + 0.6f, -12f, -6f, 1.6f, 7f, "PlasticBlack", 0.0002f, false);
            foreach (var (sy, sz) in new[] { (RowA, RowAz), (RowB, RowBz) })
            {
                X("DriveShaft", 0.6f, 101f, sy, sz, 3f, "Zinc");
                foreach (float rx in new[] { -14.8f, 14.8f }) { X("DriveHub", rx, 8.2f, sy, sz, 6.6f, "PlasticGloss"); X("DriveRoller", rx, 5.4f, sy, sz, 12.4f, "Rubber"); }
                X("ShaftBushL", -47f, 2.4f, sy, sz, 7f, "PlasticGloss"); X("ShaftBushR", 50.8f, 2.6f, sy, sz, 7f, "PlasticBlack"); X("ShaftClip", 52.3f, 0.5f, sy, sz, 5f, "Zinc");
            }
            X("ShaftBushR", 50.8f, 2.6f, -23.5f, 14.7f, 7f, "PlasticBlack");

            // передняя половина: мелкая рамка — дно у щели, борта 7 мм, открыта вперёд
            C("GuideFront", -44f, 50.3f, -38f, -4.4f, -5f, -3.6f, "PlasticBlack", 0.0002f, true);
            foreach (float wx in new[] { -49.5f, 49.5f }) C("FrontWall", wx - 1f, wx + 1f, -41.5f, -7.7f, -12f, -5f, "PlasticBlack", 0.0004f, false);
            C("FrontTop", -49f, 49f, -8.5f, -7.7f, -12f, -4.2f, "PlasticBlack", 0.0003f, false);
            foreach (var (ta, tb) in new[] { (-41f, -38.5f), (-28.5f, -24.5f), (-18f, -15f), (-10f, -7.8f) }) C("WallTab", -49.6f, -48.2f, ta, tb, -5.2f, 0.4f, "PlasticBlack", 0.0002f, false);   // перемычки между щекой и рамкой, между ними виден торец щели

            C("SlotEnd", -45.5f, -44f, -41.2f, -4.4f, -5f, 1.8f, "PlasticBlack", 0.0002f, false); C("SlotEnd", 46.6f, 48.2f, -41.2f, -4.4f, -5f, 1.8f, "PlasticBlack", 0.0002f, false);   // щель закрыта с торцов

            // нижний торец над мешком: два бруска, щель между ними к выходу шире (T-06697); у заднего — две ступени, у переднего — бороздка вдоль
            MeshObj(car, "RearLip", AdmMeshKit.Plate("car_lip_r180", new[] { new Vector2(0.0002f, -0.0360f), new Vector2(-0.0009f, -0.0410f), new Vector2(-0.0005f, -0.0415f), new Vector2(0.0024f, -0.0415f), new Vector2(0.0024f, -0.0406f), new Vector2(0.0048f, -0.0406f), new Vector2(0.0048f, -0.0396f), new Vector2(0.0068f, -0.0396f), new Vector2(0.0068f, -0.0382f), new Vector2(0.0018f, -0.0382f), new Vector2(0.0018f, -0.0360f) }, 0.0935f, 'x'), new Vector3(0.00125f, 0, 0), Quaternion.identity, "PlasticBlack", true);
            MeshObj(car, "FrontLip", AdmMeshKit.Plate("car_lip_f181", new[] { new Vector2(-0.0050f, -0.0398f), new Vector2(-0.0120f, -0.0398f), new Vector2(-0.0120f, -0.0412f), new Vector2(-0.0117f, -0.0415f), new Vector2(-0.0087f, -0.0415f), new Vector2(-0.0087f, -0.0411f), new Vector2(-0.0081f, -0.0411f), new Vector2(-0.0081f, -0.0415f), new Vector2(-0.0068f, -0.0415f), new Vector2(-0.0064f, -0.0411f) }, 0.0970f, 'x'), Vector3.zero, Quaternion.identity, "PlasticBlack", true);
            MeshObj(car, "FrontFlare", AdmMeshKit.Plate("car_flare181", new[] { new Vector2(-0.0036f, -0.0360f), new Vector2(-0.0050f, -0.0360f), new Vector2(-0.0050f, -0.0400f), new Vector2(-0.0061f, -0.0406f) }, 0.0922f, 'x'), new Vector3(0.0021f, 0, 0), Quaternion.identity, "PlasticBlack", false);
            // справа сзади — лапка с отверстием (T-06697, T-07002)
            MeshObj(car, "EndTab", AdmMeshKit.Plate("car_tab180", new[] { new Vector2(0.0360f, 0.0066f), new Vector2(0.0485f, 0.0066f), new Vector2(0.0485f, 0.0190f), new Vector2(0.0380f, 0.0190f), new Vector2(0.0360f, 0.0170f) }, 0.0020f, 'y', new Vector2(0.0420f, 0.0130f), 0.0016f), new Vector3(0f, -0.0352f, 0f), Quaternion.identity, "PlasticBlack", false);

            // прижимные ролики: ось, посередине два держателя с прямоугольными окнами (T-06264). Концы оси — в скобах с пружинами: скоба
            // выступает из рамки (край ≈24 мм от середины, перед на 17 мм — по фото сбоку), снаружи закрыта стенкой с круглой бобышкой, изнутри видна пружина
            var coil = new Vector3[65];
            for (int i = 0; i < 65; i++) { float a = i * Mathf.PI * 0.25f; coil[i] = new Vector3(Mathf.Cos(a) * 0.0014f, Mathf.Sin(a) * 0.0014f, i * 0.000135f); }
            var coilMesh = AdmMeshKit.Tube("car_spring181", coil, 0.00028f, 6, 2);
            const float PressZ = -7f;
            foreach (float py in new[] { RowA, RowB })
            {
                X("PressAxle", 0f, 41f, py, PressZ, 2f, "Zinc");
                foreach (float sd in new[] { -1f, 1f })
                {
                    void S(string n, float xa, float xb, float ya, float yb, float za, float zb, string m, float r) => C(n, sd > 0f ? xa : -xb, sd > 0f ? xb : -xa, py + ya, py + yb, za, zb, m, r, false);
                    X("PressRoller", sd * 14.2f, 5.2f, py, PressZ, 10.4f, "Rubber"); X("PressHub", sd * 14.2f, 6f, py, PressZ, 4.4f, "PlasticGloss");
                    S("RollerPocket", 10.8f, 17.4f, -4.4f, 4.4f, -5.1f, -5f, "Void", 0f);
                    S("Holder", 4.6f, 9.8f, -4.4f, 4.4f, -12.8f, -4.9f, "PlasticBlack", 0.0008f);
                    S("HolderSlot", 6f, 8.3f, 2f, 3.3f, -12.88f, -12.7f, "Void", 0f); S("HolderSlot", 6f, 8.3f, -3.3f, -2f, -12.88f, -12.7f, "Void", 0f);
                    S("SpringLeg", 17.9f, 23.6f, 3.1f, 4.3f, -16.2f, -4.9f, "PlasticBlack", 0.0003f); S("SpringLeg", 17.9f, 23.6f, -4.3f, -3.1f, -16.2f, -4.9f, "PlasticBlack", 0.0003f);
                    S("SpringWall", 22.8f, 24f, -4.3f, 4.3f, -16.4f, -4.9f, "PlasticBlack", 0.0003f);
                    X("SpringBoss", sd * 24.3f, 0.8f, py, -8.2f, 8.4f, "PlasticBlack"); X("SpringBoss", sd * 24.6f, 1f, py, -8.2f, 6.4f, "PlasticGloss"); X("SpringBossPin", sd * 25f, 0.8f, py, -8.2f, 2.4f, "PlasticBlack");
                    S("HolderGuide", 10.2f, 10.8f, 2.6f, 5f, -11f, -4.9f, "PlasticBlack", 0.0002f); S("HolderGuide", 10.2f, 10.8f, -5f, -2.6f, -11f, -4.9f, "PlasticBlack", 0.0002f);
                    S("SpringPlate", 17.6f, 24f, -4.5f, 4.5f, -17.2f, -16f, "PlasticBlack", 0.0005f);
                    MeshObj(car, "PressSpring", coilMesh, new Vector3(sd * 0.0195f, py * 0.001f, -0.0163f), Quaternion.identity, "Zinc", false);
                }
            }
            Z("SensorPost", 12.4f, -23.1f, -14.2f, -4.9f, 3.6f, "PlasticBlack");

            BuildCarriageGears(top, car);
            BuildEndPlate(car);
        }

        /// <summary>Шестерни слева у каретки: место и число зубьев — v5_pedestal_gears_side, глубина — v5_carriage_jam_banknote. Повёрнуты так, что зубья входят друг в друга.</summary>
        static void BuildCarriageGears(Transform top, Transform car)
        {
            // (z, y) в осях каретки, радиус по вершинам, зубья, поворот; верхние две сидят на лотке, остальные — на каретке
            var at = new[] { new Vector2(23.1f, 17.5f), new Vector2(13.0f, 6.3f), new Vector2(21.8f, -5.6f), new Vector2(5.5f, -13.8f), new Vector2(14.7f, -23.5f), new Vector2(4.6f, -32.1f) };
            var rad = new[] { 10.8f, 5.5f, 10.8f, 8.6f, 5.5f, 9.0f };
            var cnt = new[] { 22, 10, 22, 16, 10, 17 };
            float turn = 0f;
            for (int i = 0; i < 6; i++)
            {
                float r = rad[i] * 0.001f, pitch = 360f / cnt[i]; int n = cnt[i]; bool small = n == 10, green = i == 5;
                if (i > 0)
                {   // в точке касания зуб предыдущей шестерни смотрит во впадину этой
                    float dir = Mathf.Atan2(at[i].y - at[i - 1].y, at[i].x - at[i - 1].x) * Mathf.Rad2Deg;
                    float phase = Mathf.Repeat((dir - turn) * cnt[i - 1] / 360f, 1f);
                    turn = dir + 180f + (phase + 0.5f) * pitch;
                }
                var pts = new Vector2[n * 8];
                for (int k = 0; k < n; k++)
                    for (int j = 0; j < 8; j++)
                    {
                        float u = new[] { -0.33f, -0.24f, -0.15f, -0.07f, 0.07f, 0.15f, 0.24f, 0.33f }[j], d = new[] { 2.2f, 1.5f, 0.35f, 0f, 0f, 0.35f, 1.5f, 2.2f }[j];
                        float a = ((k + u) * pitch + turn) * Mathf.Deg2Rad; pts[k * 8 + j] = new Vector2(Mathf.Cos(a) * (r - d * 0.001f), Mathf.Sin(a) * (r - d * 0.001f));
                    }
                Transform par = i < 2 ? top : car; float ox = i < 2 ? 0f : -0.0010f;
                float th = small ? 0.0034f : 0.0041f, gx = (small ? -0.0536f : -0.0546f) + ox, gy = at[i].y * 0.001f, gz = at[i].x * 0.001f, bore = r - 0.0031f;
                string mat = green ? "GearGreen" : "PlasticBlack"; var side = Quaternion.Euler(0, 0, 90);
                void Disc(string nm, float x, float len, float dia, string m) => Cyl(par, nm, new Vector3(x, gy, gz), new Vector3(dia, len, dia), m, side);
                if (small) MeshObj(par, "RackGear", AdmMeshKit.Plate("car_gear175_" + i, pts, th, 'x'), new Vector3(gx, gy, gz), Quaternion.identity, mat, false);
                else
                {   // венец с настоящей выборкой: внутри тонкий диск, спицы и ступица
                    MeshObj(par, "RackGear", AdmMeshKit.Plate("car_gear175_" + i, pts, th, 'x', Vector2.zero, bore), new Vector3(gx, gy, gz), Quaternion.identity, mat, false);
                    Disc("GearWeb", gx, green ? 0.0030f : 0.0014f, 2f * bore + 0.0002f, mat);
                    if (green) { Disc("GearRing", gx, 0.0038f, 0.0098f, mat); Disc("GearCup", gx, 0.0041f, 0.0080f, "PlasticBlack"); Disc("GearWasher", gx, 0.0045f, 0.0064f, "SteelSatin"); }
                    else
                        foreach (float qa in n == 16 ? new[] { 45f, 135f } : new[] { 5f, 95f })
                            Box(par, "GearSpoke", new Vector3(gx, gy, gz), new Vector3(0.0032f, 2f * bore + 0.0004f, 0.0009f), mat, false, 0f).transform.localRotation = Quaternion.Euler(qa, 0, 0);
                }
                if (!green) Disc("GearHub", gx, th + 0.0008f, small ? 0.0054f : 0.0062f, "PlasticBlack");
                Disc("GearShaft", gx - th * 0.5f, 0.0026f, 0.0036f, "Zinc"); Disc("GearShaftTip", gx - th * 0.5f - 0.0016f, 0.0010f, 0.0020f, "Zinc");
                float x0 = gx + th * 0.5f, x1 = -0.0490f + ox; Disc("GearSpacer", (x0 + x1) * 0.5f, x1 - x0, 0.0046f, "Zinc");
            }
        }

        /// <summary>Датчик каретки ADM END PLATE (T-06784): две одинаковые платы 19×6 мм — излучатель сзади, фотоприёмник спереди, обе на стойках с одним винтом,
        /// глазками к щели; наружу смотрят пайка, овальное окно с проводами и винт (T-06264). Провода сходятся в белый разъём платы SENSE_END.</summary>
        static void BuildEndPlate(Transform car)
        {
            var ep = Node("end_plate", car, new Vector3(-0.0165f, -0.0230f, 0.0142f)); var et = ep.transform;
            Vector3 P(float x, float y, float z) => new Vector3(x * 0.001f + 0.0165f, y * 0.001f + 0.0230f, z * 0.001f - 0.0142f);
            void E(string n, float xa, float xb, float ya, float yb, float za, float zb, string m, bool col) => Box(et, n, P((xa + xb) * 0.5f, (ya + yb) * 0.5f, (za + zb) * 0.5f), new Vector3((xb - xa) * 0.001f, (yb - ya) * 0.001f, (zb - za) * 0.001f), m, col, 0.0001f);
            void D(string n, float x, float y, float za, float zb, float dia, string m) => Cyl(et, n, P(x, y, (za + zb) * 0.5f), new Vector3(dia * 0.001f, (zb - za) * 0.001f, dia * 0.001f), m, Quaternion.Euler(90, 0, 0));
            E("SenseEnd", -28.5f, -6.5f, -28.6f, -17.6f, 13.6f, 14.8f, "PcbGreen", true);
            foreach (float cx in new[] { -21.4f, -13.6f })
            {   // белые разъёмы: левый — на кабель XP20, в правый воткнут датчик
                E("SenseConn", cx - 2.4f, cx + 2.4f, -26.6f, -20.2f, 14.8f, 19.2f, "White", false); E("SenseConnIn", cx - 1.6f, cx + 1.6f, -25.8f, -21f, 19.1f, 19.3f, "Void", false);
            }
            foreach (var (sx, sy) in new[] { (-26.6f, -19.6f), (-8.6f, -26.6f) }) { PanScrew(et, "SenseScrew", P(sx, sy, 14.8f), 0.0036f, 20f, Quaternion.Euler(90, 0, 0)); D("SensePost", sx, sy, 1.7f, 13.7f, 3.4f, "PlasticBlack"); }
            foreach (float s in new[] { -1f, 1f })
            {   // s = −1 — передняя плата, +1 — задняя; наружная сторона — от щели
                float zi = s < 0f ? -14.2f : 11.9f, zo = zi + s * 1f, lens = s < 0f ? -4.6f : 1.4f; string pcb = "PcbTeal";
                E("EyeBoard", -4f, 15f, -26f, -20.2f, Mathf.Min(zi, zo), Mathf.Max(zi, zo), pcb, true);
                E("EyeBase", -2.4f, 0.8f, -24.7f, -21.5f, Mathf.Min(zi, zi - s * 5f), Mathf.Max(zi, zi - s * 5f), "PlasticBlack", false);
                D("EyeLens", -0.8f, -23.1f, Mathf.Min(zi - s * 5f, lens), Mathf.Max(zi - s * 5f, lens), 2.8f, s < 0f ? "PlasticGloss" : "White");
                foreach (float dy in new[] { -24.3f, -21.9f }) D("EyeSolder", -0.8f, dy, Mathf.Min(zo, zo + s * 0.5f), Mathf.Max(zo, zo + s * 0.5f), 1.1f, "Zinc");
                E("EyeOval", 4f, 8f, -24.2f, -22f, Mathf.Min(zo, zo + s * 0.05f), Mathf.Max(zo, zo + s * 0.05f), "Void", false);
                PanScrew(et, "EyeScrew", P(12.4f, -23.1f, zo), 0.0046f, 35f, Quaternion.Euler(s * 90f, 0, 0));
                if (s > 0f) D("SensePost", 12.4f, -23.1f, 1.7f, 11.9f, 3.6f, "PlasticBlack");
            }

            void W(string key, string m, Vector3[] pts) => MeshObj(et, "SenseWire", AdmMeshKit.Tube("car_wire180_" + key, pts, 0.00045f, 8, 6), Vector3.zero, Quaternion.identity, m, false);
            foreach (var (k, m, o) in new[] { ("r", "WireRedDk", 0f), ("b", "CableBlack", 1.1f) })   // приёмник: красный и чёрный — из окна платы в обход нижнего ряда и вдоль края к мешку, у левого торца — назад, к разъёму
                W("front" + k, m, new[] { P(5.4f + o, -23.4f, -14.6f), P(5.6f + o, -23f, -16f), P(8f + o, -21.4f, -15.8f), P(16f + o, -21f, -13f), P(26f + o, -24f, -8.6f), P(27f + o, -33f, -6.6f), P(23f, -37.6f - o * 0.6f, -7f), P(8f, -38.2f - o * 0.6f, -7.4f), P(-20f, -38.3f - o * 0.6f, -7.2f), P(-40f, -38f - o * 0.6f, -7f), P(-46.6f, -37.6f - o * 0.8f, -5.6f), P(-47.1f, -37.4f - o * 0.8f, 0f), P(-47f, -37f - o * 0.8f, 7f), P(-46.4f, -33.5f - o * 0.8f, 13f), P(-40f, -28f + o, 18.5f), P(-25f, -23f + o, 22.4f), P(-15.4f + o, -22.4f, 21.6f), P(-14.8f + o, -22.8f, 18.6f) });
            foreach (var (k, m, o) in new[] { ("r", "WireRedDk", 0f), ("g", "WireGreenDk", 1.1f) })   // излучатель: красный и зелёный
                W("rear" + k, m, new[] { P(5.4f + o, -23.4f, 12.4f), P(5.6f + o, -23.2f, 14.2f), P(7f + o, -19.6f, 15.2f), P(2f, -18.2f - o, 16.6f), P(-5f, -19.6f - o, 20f), P(-11.6f - o, -23.6f, 21.8f), P(-12.4f - o * 0.8f, -24.6f, 18.6f) });
            Sensor(ep, 7, "carriage,bag", SensorWatch.Faulty, "XP20");
        }

        /// <summary>Горизонтальный лист с прямоугольным вырезом — из четырёх полос.</summary>
        static void PlateWithHole(Transform p, string n, float xa, float xb, float za, float zb, float hx0, float hx1, float hz0, float hz1, float y, float t, string m)
        {
            void Strip(string k, float x0, float x1, float z0, float z1) => Box(p, n + k, new Vector3((x0 + x1) / 2f, y, (z0 + z1) / 2f), new Vector3(x1 - x0, t, z1 - z0), m, true, 0f);
            Strip("", xa, xb, za, hz0); Strip("Rear", xa, xb, hz1, zb); Strip("Left", xa, hx0, hz0, hz1); Strip("Right", hx1, xb, hz0, hz1);
        }

        static void BuildHead()
        {
            var head = Group(_root, "Head");
            float y0 = SafeH, hw = HeadW / 2f, F = HeadFront;
            float hz0 = F + PanelD + 0.003f;      // между бортом и панелью видна тёмная щель ≈3 мм (v5_top_view)
            float depth = SafeBack - hz0, zc = (SafeBack + hz0) / 2f, hzS = -0.2858f;   // борта доходят до панелей: щель 2,7 мм (v5_top_view)
            // стальной корпус головы за пластиковыми панелями
            PlateWithHole(head, "Floor", -HeadW / 2f + 0.0012f, HeadW / 2f - 0.0012f, hz0, SafeBack - 0.0012f, PedHoleX0, PedHoleX1, PedHoleZ0, PedHoleZ1, y0 - 0.0046f, 0.01f, "HeadFloor");   // дно головы — верх сейфа, без ступеньки (7 ракурсов решены вместе, 23.12)
            const float RcL = 0.0030f, RcR = 0.0055f; float shw = HeadH - 0.008f;
            Box(head, "SideL", new Vector3(-hw + 0.0015f, y0 + shw / 2f, (hzS + SafeBack - RcL) / 2f), new Vector3(0.003f, shw, SafeBack - RcL - hzS), "SteelHammer", true, 0f);
            Box(head, "SideLiner", new Vector3(-hw + 0.0033f, y0 + shw / 2f - 0.0005f, (hz0 + SafeBack) / 2f), new Vector3(0.0006f, shw - 0.001f, SafeBack - hz0 - 0.008f), "HeadInside", false, 0f);
            foreach (var (sg, rc, key) in new[] { (-1f, RcL, "l"), (1f, RcR, "r") })
            {
                var arc = new List<Vector2>(); for (int k = 0; k <= 6; k++) { float a = k / 6f * Mathf.PI / 2f; arc.Add(new Vector2(sg * (hw - rc + rc * Mathf.Cos(a)), SafeBack - rc + rc * Mathf.Sin(a))); }
                arc.Add(new Vector2(sg * (hw - rc), SafeBack - rc));
                MeshObj(head, "CornerRound", AdmMeshKit.Plate("head_corner156" + key, arc.ToArray(), shw, 'y'), new Vector3(0, y0 + shw / 2f, 0), Quaternion.identity, "SteelHammer", false);
            }
            Box(head, "FloorUnder", new Vector3((PedHoleX0 - HeadW / 2f) / 2f + 0.0006f, y0 - 0.0075f, (hz0 + SafeBack) / 2f), new Vector3(PedHoleX0 + HeadW / 2f - 0.004f, 0.0040f, SafeBack - hz0 - 0.004f), "HeadFloor", false, 0f);   // подложка: в стыках плит дна не просвечивает
            // Правый борт — по изометрии руководства (docs/kb/reference/manual/v5_isometric.png) и пометкам заказчика 15.12.2026:
            // паз подключения, открытый сверху и сбоку, глубиной ≈49 мм на всю высоту головы, от ≈180 до ≈400 мм от передней
            // кромки. В заднем торце паза — привинченная пластина (смотрит вперёд): круглое отверстие — провод к терминалу,
            // прямоугольное — провод Ethernet с розеткой RJ45 («мама») на конце. Разъём 220 В (IEC C14) —
            // вверху передней стенки паза, вертикально. За пластиной — сплошная часть борта с двумя отверстиями сверху.
            // борт головы заходит вперёд в вырез боковин панелей (уступ 44→68 мм, фото v5_top_view и v5_door_bolts_display)
            var edge = Group(_root, "HeadPanelEdge");
            foreach (float sgn in new[] { -1f, 1f })
            {
                float zS = MZ(hz0), tx = sgn * (BodyW / 2f - 0.0010f);
                MeshObj(edge, "HeadSideTab", AdmMeshKit.Plate("head_side_tab188", new[] { new Vector2(F + 0.0710f, 0.0005f), new Vector2(F + 0.0710f, 0.0456f), new Vector2(F + 0.1050f, 0.0686f), new Vector2(zS, 0.0686f), new Vector2(zS, 0.0005f) }, 0.0020f, 'x'), new Vector3(tx, y0, 0), Quaternion.identity, "SteelHammer", false);
                // передняя часть листа уходит под боковину панели: видна, только когда зона выдвинута (контур — фото 2 и видео 6,5 и 14,5 с: кромка на −335, скос 46→70 мм)
                var ext = MeshObj(edge, "HeadSideTabFront", AdmMeshKit.Plate("head_side_tabf188", new[] { new Vector2(-0.3351f, 0.0005f), new Vector2(-0.3351f, 0.0462f), new Vector2(-0.2956f, 0.0700f), new Vector2(F + 0.1050f, 0.0700f), new Vector2(F + 0.1050f, 0.0686f), new Vector2(F + 0.0710f, 0.0456f), new Vector2(F + 0.0710f, 0.0005f) }, 0.0020f, 'x'), new Vector3(tx, y0, 0), Quaternion.identity, "SteelHammer", false);
                MeshObj(edge, "HeadSideTabFrontLiner", AdmMeshKit.Plate("head_side_tabl160", new[] { new Vector2(-0.3345f, 0.0010f), new Vector2(-0.3345f, 0.0460f), new Vector2(-0.2952f, 0.0696f), new Vector2(zS, 0.0696f), new Vector2(zS, 0.0010f) }, 0.0004f, 'x'), new Vector3(tx - sgn * 0.0013f, y0, 0), Quaternion.identity, "ShelfBlack", false);   // изнутри лист гладко-чёрный (фото 2)
            }
            // щель борт — панель: внутри темно (полая панель), сквозь неё ничего не просвечивает
            foreach (float sgn in new[] { -1f, 1f })
            {
                Box(edge, "HeadGapDark", new Vector3(sgn * (BodyW / 2f - 0.0024f), y0 + 0.0893f, -0.2875f), new Vector3(0.0142f, 0.0432f, 0.0014f), "Void", false, 0f);
                Box(edge, "HeadGapDark", new Vector3(sgn * (BodyW / 2f - 0.0024f), y0 + 0.0225f, -0.32135f), new Vector3(0.0142f, 0.043f, 0.0046f), "Void", false, 0f);
                Box(edge, "HeadGapDark", new Vector3(sgn * (BodyW / 2f - 0.0024f), y0 + 0.0557f, F + 0.0902f), new Vector3(0.0142f, 0.0014f, 0.0425f), "Void", false, 0f).transform.localRotation = Quaternion.Euler(-36.3f, 0, 0);
            }
            float sh = HeadH - 0.008f, nd = NicheD, nzA = NicheZ0, nzB = NicheZ1, xi = hw - nd;
            Box(head, "SideR_Front", new Vector3(hw - 0.0015f, y0 + sh / 2, (hzS + nzA) / 2f), new Vector3(0.003f, sh, nzA - hzS), "SteelHammer", true, 0f);   // тонкий лист, а не брусок (замечание заказчика 23.12)
            Box(head, "SideLiner", new Vector3(hw - 0.0033f, y0 + sh / 2 - 0.0005f, (hz0 + nzA) / 2f), new Vector3(0.0006f, sh - 0.001f, nzA - hz0 - 0.004f), "HeadInside", false, 0f);
            Box(head, "SideR_Rear", new Vector3(hw - 0.0015f, y0 + sh / 2, (nzB + SafeBack - RcR) / 2f), new Vector3(0.003f, sh, SafeBack - RcR - nzB), "SteelHammer", true, 0f);
            Box(head, "SideLiner", new Vector3(hw - 0.0033f, y0 + sh / 2 - 0.0005f, (nzB + SafeBack) / 2f), new Vector3(0.0006f, sh - 0.001f, SafeBack - nzB - 0.012f), "HeadInside", false, 0f);
            Box(head, "NicheFront", new Vector3(hw - nd / 2f, y0 + sh / 2f, nzA - 0.0015f), new Vector3(nd, sh, 0.003f), "HeadInside", false, 0.001f);
            Box(head, "NicheInner", new Vector3(xi - 0.0015f, y0 + sh / 2f, (nzA + nzB) / 2f), new Vector3(0.003f, sh, nzB - nzA), "HeadInside", true, 0.001f);
            Box(head, "NicheFloor", new Vector3(hw - nd / 2f, y0 + 0.0012f, (nzA + nzB) / 2f), new Vector3(nd, 0.002f, nzB - nzA), "Steel", false, 0.001f);
            // Разъём 220 В IEC C14 («мама» под шнур питания, по пометке заказчика) — вверху передней стенки паза, смотрит назад
            // вдоль паза, расположен ВЕРТИКАЛЬНО: фланец 22×50 мм с ушками и винтами сверху/снизу, окно 20×27 мм со скосами,
            // три штыря; в него вставлена вилка C13 шнура питания.
            var iec = Group(head, "IEC_C14");
            float pwY = y0 + 0.037f, pwX = 0.2165f, fz = nzA + 0.0015f;   // центр разъёма 37 мм от дна и 216,5 от оси: гайка, наконечники и хвостовик вилки сняты с двух-четырёх ракурсов
            Box(iec, "Flange", new Vector3(pwX, pwY, fz), new Vector3(0.022f, 0.05f, 0.003f), "PlasticBlack", true, 0.004f);
            foreach (float sy in new[] { 0.019f, -0.019f })
            {
                Cyl(iec, "ScrewHole", new Vector3(pwX, pwY + sy, fz + 0.0016f), new Vector3(0.0055f, 0.0004f, 0.0055f), "Rubber", Quaternion.Euler(90, 0, 0));
                Cyl(iec, "Screw", new Vector3(pwX, pwY + sy, fz + 0.0019f), new Vector3(0.0045f, 0.0008f, 0.0045f), "Zinc", Quaternion.Euler(90, 0, 0));
            }
            Box(iec, "Shroud", new Vector3(pwX, pwY, fz + 0.004f), new Vector3(0.024f, 0.031f, 0.006f), "PlasticBlack", false, 0.002f);
            // вилка C13 шнура питания, вставленная в разъём (выходит назад вдоль паза)
            Box(iec, "PlugC13", new Vector3(pwX, pwY, fz + 0.0125f), new Vector3(0.0205f, 0.0275f, 0.0195f), "PlasticBlack", false, 0.0040f);
            foreach (float zc2 in new[] { 0.0232f, 0.0268f }) Box(iec, "PlugCollar", new Vector3(pwX, pwY, fz + zc2), new Vector3(0.0118f, 0.0130f, 0.0020f), "PlasticBlack", false, 0.0008f);   // два пояска и ребристый хвостовик (фото 1 крупно)
            Cyl(iec, "PlugBootCore", new Vector3(pwX, pwY, fz + 0.0350f), new Vector3(0.0062f, 0.0240f, 0.0062f), "PlasticBlack", Quaternion.Euler(90, 0, 0));
            for (int k = 0; k < 6; k++) { float rd = Mathf.Lerp(0.0104f, 0.0078f, k / 5f); Cyl(iec, "PlugBootRib", new Vector3(pwX, pwY, fz + 0.0300f + k * 0.0032f), new Vector3(rd, 0.0019f, rd), "PlasticBlack", Quaternion.Euler(90, 0, 0)); }
            Box(iec, "InletBody", new Vector3(pwX, pwY, nzA - 0.0110f), new Vector3(0.0225f, 0.0300f, 0.0140f), "PlasticBlack", false, 0.0015f);   // тыл разъёма в коробе УЗО
            foreach (float sy in new[] { 0.0195f, -0.0195f }) { Cyl(iec, "InletNut", new Vector3(pwX, pwY + sy, nzA - 0.0055f), new Vector3(0.0062f, 0.0034f, 0.0062f), "Zinc", Quaternion.Euler(90, 0, 0)); Cyl(iec, "InletScrewEnd", new Vector3(pwX, pwY + sy, nzA - 0.0095f), new Vector3(0.0032f, 0.0050f, 0.0032f), "Zinc", Quaternion.Euler(90, 0, 0)); }
            float pwZ = fz + 0.0460f;
            // привинченная пластина в заднем торце паза (с отбортовкой и винтами)
            var conn = Group(head, "ConnectionPanel");
            float cpz = nzB - 0.0015f, cx = hw - nd / 2f;
            // пластина — на всю высоту головы, до крышки: между её верхом и крышкой зазора нет (замечание заказчика 23.12 к сборке 110:
            // при высоте 122 мм сверху оставалась щель 11 мм, через которую было видно внутрь головы)
            Box(conn, "Plate", new Vector3(cx + 0.0005f, y0 + 0.002f + (HeadH - 0.0104f) / 2f, cpz), new Vector3(nd - 0.001f, HeadH - 0.0104f, 0.003f), "Steel", true, 0.001f);   // наружный край вровень с боковым листом: миллиметровая ступенька на ребре искрила
            Box(conn, "FlangeOuter", new Vector3(hw - 0.0052f, y0 + 0.002f + (HeadH - 0.0104f) / 2f, cpz + 0.004f), new Vector3(0.004f, HeadH - 0.0104f, 0.008f), "Steel", false, 0.001f);   // отбортовка за боковым листом: вровень с ним она рябила на ребре
            // вверху стенку держит винт с чёрной пластиковой рукояткой — её снимают руками (заказчик 26.12; отверстие — изометрия PNR_mestov5)
            {
                var kn = Group(conn, "PanelKnob"); kn.localPosition = new Vector3(0.2255f, y0 + 0.0985f, cpz - 0.0015f); var fw = Quaternion.Euler(90, 0, 0);
                Cyl(kn, "KnobNeck", new Vector3(0, 0, -0.0025f), new Vector3(0.0078f, 0.0052f, 0.0078f), "PlasticBlack", fw);
                Cyl(kn, "KnobHead", new Vector3(0, 0, -0.0094f), new Vector3(0.0126f, 0.0088f, 0.0126f), "PlasticBlack", fw);
                Cyl(kn, "KnobCap", new Vector3(0, 0, -0.0095f), new Vector3(0.0112f, 0.0102f, 0.0112f), "PlasticBlack", fw);
                for (int k = 0; k < 16; k++) { float a = k * Mathf.PI / 8f; Cyl(kn, "KnobRib", new Vector3(Mathf.Cos(a) * 0.0061f, Mathf.Sin(a) * 0.0061f, -0.0094f), new Vector3(0.0018f, 0.0080f, 0.0018f), "PlasticBlack", fw); }
            }
            // два винта — вплотную над окном сетевого разъёма и под ним (та же изометрия)
            foreach (float sy in new[] { -0.0145f, 0.0145f })
                Cyl(conn, "Screw", new Vector3(0.2255f, y0 + 0.048f + sy, cpz - 0.0016f), new Vector3(0.004f, 0.001f, 0.004f), "Zinc", Quaternion.Euler(90, 0, 0));
            // круглое отверстие (выше) — провод к терминалу
            float tmY = y0 + 0.082f, rjY = y0 + 0.048f;   // шнур терминала входит в середину отверстия
            Cyl(conn, "TermGrommet", new Vector3(0.2255f, tmY, cpz - 0.002f), new Vector3(0.015f, 0.003f, 0.015f), "Rubber", Quaternion.Euler(90, 0, 0));
            // прямоугольное отверстие (ниже) — провод Ethernet с «мамой» RJ45 на конце
            Box(conn, "EthWindow", new Vector3(0.2255f, rjY, cpz - 0.0018f), new Vector3(0.012f, 0.02f, 0.001f), "Rubber", false, 0.001f);
            MeshObj(conn, "EthCable", AdmMeshKit.Tube("eth_pigtail", new[] {
                new Vector3(0.2255f, rjY, cpz - 0.002f), new Vector3(0.2295f, rjY - 0.006f, cpz - 0.025f),
                new Vector3(hw + 0.01f, y0 + 0.012f, cpz - 0.045f), new Vector3(hw + 0.028f, y0 - 0.04f, cpz - 0.05f), new Vector3(hw + 0.034f, y0 - 0.1f, cpz - 0.052f) }, 0.0028f),
                Vector3.zero, Quaternion.identity, "PlasticBlack", false);   // хвост от платы до переходника — чёрный (замечание заказчика 23.12); белый — только сетевой кабель после переходника
            float rjZ = cpz - 0.052f;
            Box(conn, "EthCoupler", new Vector3(hw + 0.034f, y0 - 0.115f, rjZ), new Vector3(0.018f, 0.032f, 0.02f), "PlasticBlack", false, 0.003f);
            Box(conn, "EthPlug", new Vector3(hw + 0.034f, y0 - 0.14f, rjZ), new Vector3(0.014f, 0.022f, 0.016f), "PlasticClear", false, 0.002f);
            float iecZ = pwZ, iecY = pwY;
            float iecXw = pwX;
            // задний правый угол (видео 22.12, 2 с; фото 1): за пазом — горизонтальная молотковая пластина вровень с отбортовками,
            // от внутренней стенки паза до борта и до задней стенки; справа два отверстия ≈14 мм (≈30 мм между центрами),
            // слева у кромки два винта
            {
                float cpx0 = 0.1845f, cpx1 = hw - 0.0003f, cpz0 = nzB, cpz1 = 0.2060f, cpy = y0 + HeadH - 0.0090f;
                Box(head, "CornerPlate", new Vector3((cpx0 + cpx1) / 2f, cpy, (cpz0 + cpz1) / 2f), new Vector3(cpx1 - cpx0, 0.002f, cpz1 - cpz0), "HeadTop", false, 0f);
                var plug = AdmMeshKit.Lathe("corner_plug118", new[] { new Vector2(0.0074f, 0f), new Vector2(0.0073f, -0.0005f), new Vector2(0.0066f, -0.0010f), new Vector2(0.0048f, -0.0014f), new Vector2(0.0024f, -0.0016f), new Vector2(0.0001f, -0.0017f) }, 40);
                foreach (float hz in new[] { 0.1442f, 0.1775f })
                    MeshObj(head, "CornerPlug", plug, new Vector3(0.2246f, cpy + 0.0010f, hz), Quaternion.Euler(90, 0, 0), "PlasticDark", false);   // чёрные выпуклые заглушки Ø14,8 мм (фото 1 сверху)
                Box(head, "CornerSlit", new Vector3(xi + 0.0052f, cpy + 0.0011f, nzB + 0.0055f), new Vector3(0.0008f, 0.0003f, 0.0110f), "Void", false, 0f);   // прорезь у сгиба пластины
                foreach (float hz in new[] { 0.1174f, 0.1822f })
                    Cyl(head, "CornerScrew", new Vector3(0.1965f, cpy + 0.0014f, hz), new Vector3(0.0055f, 0.001f, 0.0055f), "Zinc");
            }
            // верхняя отбортовка внутренней стенки паза — в зону валидатора: сзади ≈24 мм, со ступенькой у −0,061 сужается до ≈10 мм
            // (видео 22.12 и фото 1: ступенька в одном и том же месте)
            {
                float fy = y0 + HeadH - 0.0087f, zj = -0.0850f;
                Box(head, "NicheFlange", new Vector3(xi - 0.0115f, fy, (zj + nzB) / 2f), new Vector3(0.023f, 0.002f, nzB - zj), "HeadTop", false, 0.0005f);
                Box(head, "NicheFlange", new Vector3(xi - 0.0052f, fy, (nzA - 0.003f + zj) / 2f), new Vector3(0.0105f, 0.002f, zj - nzA + 0.003f), "HeadTop", false, 0.0005f);
            }
            // справа от рельса до стенки паза — молотковая полка на 45 мм от дна, задний край на 85: белый толстый и жёлто-зелёный провода уходят под неё (фото 1, видео 11 и 14,5 с)
            Box(head, "NicheLedge", new Vector3(0.1808f, y0 + 0.0440f, -0.0270f), new Vector3(0.0344f, 0.002f, 0.2250f), "SteelHammer", false, 0.0004f);
            BuildCables(BodyW / 2f, y0, MZ(iecZ), MZ(rjZ), MX(iecXw), iecY, MX(cx), tmY, MZ(cpz));
            Box(head, "Back", new Vector3((RcL - RcR) / 2f, y0 + (HeadH - 0.008f) / 2, SafeBack - 0.0015f), new Vector3(HeadW - RcL - RcR, HeadH - 0.008f, 0.003f), "SteelHammer", true, 0f);
            Box(head, "BackLiner", new Vector3(0, y0 + (HeadH - 0.009f) / 2, SafeBack - 0.0033f), new Vector3(HeadW - 0.012f, HeadH - 0.009f, 0.0006f), "HeadInside", false, 0f);
            // перегородка между зонами — ниже кабель-цепей: на фото сверху цепи лежат поверх неё (неподвижные ветви обеих
            // цепей и их концевики — над перегородкой и левее неё)
            Box(head, "Divider", new Vector3(-0.0092f, y0 + 0.0220f, zc + 0.02f), new Vector3(0.002f, 0.044f, depth - 0.06f), "HeadInside");
            {   // видео 22.12 (2 с и 6,5 с — одинаково при задвинутой и выдвинутой сервисной зоне, значит неподвижна): по верху
                // перегородки спереди — молотковая полка ≈25 мм с винтами от передней поперечины назад ≈150 мм, к её заднему концу
                // крепятся концевики цепей; сзади короткая планка с двумя винтами
                // высота полки 45 мм от дна, на 66 мм ниже отбортовок (все ракурсы сошлись до 1 мм); поперёк — две тёмные щели, у заднего края листы отогнуты
                void Dv(string n, float za, float zb, float top2) { Box(head, n, new Vector3(-0.0205f, y0 + top2 - 0.0010f, (za + zb) / 2f), new Vector3(0.0199f, 0.002f, zb - za), n == "DividerShelf" ? "HammerLit" : "HammerMid", false, 0.0004f); }
                Dv("DividerShelf", -0.2634f, -0.1402f, 0.0452f); Dv("DividerShelfTab", -0.1383f, -0.1262f, 0.0444f); Dv("DividerShelfTab", -0.1243f, -0.0760f, 0.0444f);
                foreach (float ez in new[] { -0.1409f, -0.1255f }) Box(head, "DividerShelfEdge", new Vector3(-0.0205f, y0 + (ez < -0.13f ? 0.0453f : 0.0445f), ez), new Vector3(0.0197f, 0.0004f, 0.0016f), "FoldGlint", false, 0f);
                Box(head, "DividerFrontLip", new Vector3(-0.0172f, y0 + 0.0430f, -0.2668f), new Vector3(0.0405f, 0.0040f, 0.0046f), "HammerMid", false, 0f); Box(head, "DividerFrontLipEdge", new Vector3(-0.0172f, y0 + 0.0452f, -0.2648f), new Vector3(0.0400f, 0.0005f, 0.0008f), "EdgeGlint", false, 0f);   // спереди поперечная планка со светлой кромкой (видео 2 и 4,5 с)
                Box(head, "DividerDark", new Vector3(-0.0221f, y0 + 0.0400f, -0.1330f), new Vector3(0.0231f, 0.0010f, 0.0200f), "Void", false, 0f);
                Box(head, "DividerShelfSide", new Vector3(-0.0326f, y0 + 0.0415f, -0.2020f), new Vector3(0.0044f, 0.0060f, 0.1230f), "ShelfBlack", false, 0f); Box(head, "DividerShelfLine", new Vector3(-0.0345f, y0 + 0.0448f, -0.2020f), new Vector3(0.0006f, 0.0005f, 0.1230f), "EdgeGlint", false, 0f);
                Box(head, "DividerCap", new Vector3(-0.0272f, y0 + 0.0455f, 0.0590f), new Vector3(0.0378f, 0.003f, 0.2700f), "HeadTop", false, 0.0006f);
                Box(head, "DividerCapSide", new Vector3(-0.0456f, y0 + 0.0225f, 0.0590f), new Vector3(0.0012f, 0.0440f, 0.2690f), "HeadInside", false, 0f);
                Box(head, "DividerCapTab", new Vector3(-0.0176f, y0 + 0.0480f, 0.1985f), new Vector3(0.0225f, 0.002f, 0.0125f), "SteelHammer", false, 0.0005f); Cyl(head, "DividerCapScrew", new Vector3(-0.0143f, y0 + 0.0497f, 0.1975f), new Vector3(0.0064f, 0.0014f, 0.0066f), "Zinc");
                foreach (float shz in new[] { -0.2429f, -0.1559f, -0.1322f, -0.1157f })
                    Cyl(head, "DividerShelfBolt", new Vector3(-0.0165f, y0 + (shz < -0.137f ? 0.0457f : 0.0449f), shz), new Vector3(0.0066f, 0.0012f, 0.0066f), "BoltBright");   // заклёпки Ø6 (фото 1 крупно)
            }

            // крышка — тонкий лист на отбортовках: передний край почти вровень с передней кромкой поперечины, под ним узкая тёмная щель; спереди лист загнут вниз
            // лапками под винты: у правого угла и посередине (v5_top_zones_full_out), у левого угла — по заклёпочной гайке в том же месте (фото 2 без крышки)
            const float lidT = 0.0020f, barFront = -0.2921f; float tz0 = barFront - 0.0014f, tdep = HeadRear + 0.001f - tz0;
            var top = Node("top_cover", _root, new Vector3(0, LidTop - lidT / 2f, tz0 + tdep / 2f));
            top.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.25f, 0.25f);
            // крышка с вырезом над пазом подключения справа
            {
                float zc0 = tz0 + tdep / 2f, za = MZ(NicheZ0) - zc0, zt0 = -tdep / 2f, nD = MX(0.049f), wN = BodyW - nD;
                // крышка — один лист (фото v5_top_view: швов поперёк нет): части без скруглений на стыках; покрытие — чёрная шагрень, полуматовая
                float hx = BodyW / 2f;
                Box(top.transform, "PlateLeft", new Vector3(-nD / 2f, 0, 0), new Vector3(wN, lidT, tdep), "LidCoat", true, 0f);
                Box(top.transform, "PlateFrontR", new Vector3(hx - nD / 2f, 0, (zt0 + za) / 2f), new Vector3(nD, lidT, za - zt0), "LidCoat", true, 0f);
                // за пазом крышки нет: там всегда видна угловая пластина головы с двумя заглушками (v5_top_view, pax, ингенико)
                // лапки: лист гнётся вниз по радиусу 3 мм и ложится на поперечину (справа — на стенку УЗО), 16 мм шириной и 21,5 длиной, нижние углы скруглены; винт — ровно по оси
                // лапки, в 15 мм от верха крышки, соосно заклёпочной гайке (v5_top_zones_full_out крупно, гайки — фото 2)
                foreach (var (k, txc, tw, lay) in new[] { ("r", 0.2342f, 0.0164f, -0.2951f), ("m", -0.0430f, 0.0148f, barFront - 0.0014f), ("l", -0.2342f, 0.0164f, barFront - 0.0014f) })
                {
                    const float tt2 = 0.0015f, ro = 0.0032f, drop = 0.0215f, sdr = 0.0150f, rc = 0.0022f; float zb3 = zt0 + 0.0005f, zi = lay - zc0, zo = zi - tt2, yt3 = lidT / 2f, yb3 = yt3 - drop, ya3 = yt3 - ro;
                    var pf3 = new List<Vector2> { new Vector2(zb3, yt3) };
                    for (int q = 0; q <= 8; q++) { float a = Mathf.PI / 2f * (1f + q / 8f); pf3.Add(new Vector2(zo + ro + ro * Mathf.Cos(a), ya3 + ro * Mathf.Sin(a))); }
                    for (int q = 8; q >= 0; q--) { float a = Mathf.PI / 2f * (1f + q / 8f), ri = ro - tt2; pf3.Add(new Vector2(zo + ro + ri * Mathf.Cos(a), ya3 + ri * Mathf.Sin(a))); }
                    pf3.Add(new Vector2(zb3, yt3 - tt2));
                    MeshObj(top.transform, "LidTabBend", AdmMeshKit.Plate("lid_bend190" + k, pf3.ToArray(), tw, 'x'), new Vector3(txc, 0, 0), Quaternion.identity, "LidTab", false);
                    var fp3 = new List<Vector2> { new Vector2(-tw / 2f, ya3), new Vector2(tw / 2f, ya3) };
                    for (int q = 0; q <= 5; q++) { float a = -Mathf.PI / 2f * q / 5f; fp3.Add(new Vector2(tw / 2f - rc + rc * Mathf.Cos(a), yb3 + rc + rc * Mathf.Sin(a))); }
                    for (int q = 0; q <= 5; q++) { float a = -Mathf.PI / 2f * (1f + q / 5f); fp3.Add(new Vector2(-tw / 2f + rc + rc * Mathf.Cos(a), yb3 + rc + rc * Mathf.Sin(a))); }
                    MeshObj(top.transform, "LidTab", AdmMeshKit.Plate("lid_tab190" + k, fp3.ToArray(), tt2, 'z'), new Vector3(txc, 0, (zi + zo) / 2f), Quaternion.identity, "LidTab", false);
                    // разгрузочные прорези по краям сгиба
                    foreach (float cs in new[] { -1f, 1f }) if (Mathf.Abs(txc + cs * tw / 2f) < BodyW / 2f - 0.002f)
                        Box(top.transform, "LidTabCut", new Vector3(txc + cs * (tw / 2f + 0.0004f), yt3 - 0.0009f, zt0 + 0.0009f), new Vector3(0.0008f, 0.0021f, 0.0020f), "Void", false, 0f);
                    // винт с полукруглой головкой Ø5,6 под крест на шайбе Ø7,8
                    var ax3 = Quaternion.Euler(90, 0, 0); var pSc = new Vector3(txc, yt3 - sdr, zo);
                    Cyl(top.transform, "LidScrewWasher", pSc + new Vector3(0, 0, -0.0003f), new Vector3(0.0078f, 0.0008f, 0.0078f), "Zinc", ax3);
                    MeshObj(top.transform, "LidScrew", AdmMeshKit.Lathe("lid_screw190", new[] { new Vector2(0.0028f, 0f), new Vector2(0.0028f, -0.0007f), new Vector2(0.0024f, -0.0015f), new Vector2(0.0014f, -0.0020f), new Vector2(0.00001f, -0.0022f) }, 28), pSc + new Vector3(0, 0, -0.0006f), Quaternion.identity, "Zinc", false);
                    foreach (float qa in new[] { 45f, 135f }) Box(top.transform, "LidScrewSlot", pSc + new Vector3(0, 0, -0.0027f), new Vector3(0.0028f, 0.0006f, 0.0004f), "Void", false, 0f).transform.localRotation = Quaternion.Euler(0, 0, qa);
                }
                // край листа нависает над поперечиной на 1,4 мм: под ним на её передней стенке — тень
                Box(top.transform, "LidShadow", new Vector3(0, -lidT / 2f - 0.0017f, barFront - 0.0002f - zc0), new Vector3(BodyW - 0.004f, 0.0032f, 0.0003f), "Void", false, 0f);
            }
            // оранжевая наклейка 49×21 мм на левом борту головы у заднего края (v5_top_view); текст на фото не читается — строки условные
            Decal(_root, "SideOrangeSticker", new Vector3(-BodyW / 2f - 0.0004f, y0 + 0.042f, HeadFront + 0.5235f), new Vector2(0.049f, 0.021f), "T_SideOrange", Quaternion.Euler(0, 90, 0));
            // шильдик АДМ (фото v5_top_view): белая наклейка ≈60×90 мм справа у переднего края крышки, текст вдоль глубины
            Decal(top.transform, "ServiceSticker", new Vector3(0.1733f, lidT / 2f + 0.0002f, -0.2390f - (tz0 + tdep / 2f)), new Vector2(0.101f, 0.052f), "T_Nameplate", Quaternion.Euler(90, 0, 0), true);

            // ---- сервисная зона (левый ящик): выдвигается вперёд на 375 мм
            var sd = Node("service_drawer", _root, new Vector3(-hw + SvcW / 2f, y0, 0));
            var sdc = sd.GetComponent<AdmComponent>();
            sdc.motion = MotionKind.Slide; sdc.axis = Vector3.back; sdc.amount = 0.422f;   // фото сверху 21.12 (12:22): тыл БП на 18 мм впереди поперечины. Прежде: // ход по видео 22.12: петля цепи уходит на половину хода и в упоре прижата к концевику
            var s = sd.transform;
// лоток уходит под лицевую панель и прикручен к ней: просвета между ними нет (v5_top_zones_full_out, фото 21.12)
            Box(s, "Tray", new Vector3(0.0045f, 0.0045f, (F + 0.005f + SafeBack - 0.012f) / 2f), new Vector3(0.1750f, 0.004f, SafeBack - F - 0.017f), "TrayHammer");
            MeshObj(s, "FrontPanelLeft", AdmMeshKit.Data("svc_panel192", AdmPanelData.ServiceV, AdmPanelData.ServiceN, AdmPanelData.ServiceT), new Vector3(-SvcW / 2f - 0.0005f, 0, F), Quaternion.identity, "Panel", true);
            float pl = -SvcW / 2f - 0.0005f; // левая кромка панели; её ширина 243,5 мм, зазор до панели валидатора 2,5 мм
            
            // наклейка аппарата с принтером: 188,5×69 мм, Г-образная (левый нижний угол вырезан под принтер); 44…232,5 мм от левой
            // кромки, 18…87 мм по склону (v5_front_printer_receipt)
            Decal(s, "CashierSticker", SlopeAt(pl + 0.1416f, 0.0535f, 0.0004f), new Vector2(0.1885f, 0.0722f), "T_CashierStickerPrn", Quaternion.Euler(SlopeDeg, 0, 0), true);
            // чековый принтер: корпус 87×91 мм, 22…109 мм от левой кромки, выступает вперёд на ≈11 мм, верх уходит назад до скоса;
            // чёрное лицо, зелёный светодиод, по серому ушку с каждого бока
            {
                var prn = Group(s, "ReceiptPrinter");
                MeshObj(prn, "Bezel", AdmMeshKit.Data("printer181", AdmPanelData.PrinterV, AdmPanelData.PrinterN, AdmPanelData.PrinterT), new Vector3(pl, 0, F), Quaternion.identity, "Panel", true);
                // лицо наклонено: низ впереди (18,2 мм от панели), верх почти у панели (4,6 мм)
                var pf = Group(prn, "PrinterFront");
                pf.localPosition = new Vector3(pl + 0.06855f, 0.0450f, F - 0.0114f);
                pf.localRotation = Quaternion.Euler(Mathf.Atan2(0.0136f, 0.0842f) * Mathf.Rad2Deg, 0, 0);
                Box(pf, "Face", Vector3.zero, new Vector3(0.0812f, 0.0808f, 0.0012f), "PlasticBlack", true, 0.0005f);
                Decal(pf, "FaceDetails", new Vector3(0, 0, -0.0008f), new Vector2(0.0810f, 0.0806f), "T_PrinterFace");
                Cyl(pf, "LedRing", new Vector3(0.0346f, 0.0341f, -0.0010f), new Vector3(0.0074f, 0.0012f, 0.0074f), "Rubber", Quaternion.Euler(90, 0, 0));
                Cyl(pf, "PrnLed", new Vector3(0.0346f, 0.0341f, -0.0014f), new Vector3(0.0048f, 0.0014f, 0.0048f), "LedGreen", Quaternion.Euler(90, 0, 0));
                foreach (float ex in new[] { -0.0462f, 0.0462f })
                    Box(pf, "Ear", new Vector3(ex, -0.0040f, 0.0085f), new Vector3(0.0056f, 0.0335f, 0.011f), "Panel", false, 0.002f);
            }
            // замок сервисной зоны: лицо Ø19 мм — зеркальный хром, как и кольцо Ø21 мм вокруг него; прорезь с латунью и номер «30»
            float kx = pl + 0.1605f, ky = 0.0350f;
            Cyl(s, "KeyCylinder", new Vector3(kx, ky, F - 0.0008f), new Vector3(0.0212f, 0.0022f, 0.0212f), "Chrome", Quaternion.Euler(90, 0, 0));
            Cyl(s, "KeyFace", new Vector3(kx, ky, F - 0.0018f), new Vector3(0.0188f, 0.0006f, 0.0188f), "LockFaceChrome", Quaternion.Euler(90, 0, 0));
            Decal(s, "KeyNumber", new Vector3(kx, ky, F - 0.0023f), new Vector2(0.0212f, 0.0212f), "T_Key30", null, true);

            // ИБП — вплотную за лицевой панелью (её тыл на F + PanelD = −0,261). По фото сверху 22.12 задний торец БП при
            // задвинутой зоне ≈ на 0,107 (три замера сходятся), а при выдвинутой до упора он едва выходит из-под крышки
            // (её передний край −0,261): ход ≈375 мм. Значит ИБП короче прежних 200 мм: верх 135×≈150 мм, за ним зазор с проводами до БП.
            const float UpsL = 0.1645f, UpsW = 0.1476f, UpsX = -0.0040f;   // 148 мм, задний торец −0,124 (видео 2 с)
            const float UpsH = 0.093f, UpsY = 0.0066f + UpsH / 2f;   // верх ≈119 мм — проходит под передней поперечиной рамы головы
            var ups = Node("ups", s, new Vector3(UpsX, UpsY, F + PanelD + UpsL / 2f));
            Box(s, "UpsUnderPanel", new Vector3(UpsX, UpsY - 0.0002f, F + PanelD - 0.0060f), new Vector3(UpsW, UpsH, 0.0124f), "UpsBlack", false, 0f);
            Box(s, "UpsLidUnderPanel", new Vector3(UpsX, UpsY + UpsH / 2f + 0.0001f, F + PanelD - 0.0058f), new Vector3(UpsW + 0.002f, 0.0008f, 0.0122f), "UpsTopPlain", false, 0f);   // передний конец ИБП уходит под открытую сзади панель (фото 2)
            BuildUps(ups.transform, UpsW, UpsH, UpsL);   // ширина 135 мм — по фото 22.12 (сравнение с шириной серой панели на том же уровне)
            {   // фото сверху 22.12 и видео (5.5–6 с): у левого борта ИБП, на его заднем торце — чёрный молотковый кронштейн
                // ≈16×34 мм сверху, из него наружу (влево) выходит белая стяжка
                float ubz = F + PanelD + 0.1574f, ubx = UpsX - UpsW / 2f - 0.0030f;
                Box(s, "UpsBracketWall", new Vector3(ubx - 0.001f, (0.0066f + 0.0915f) / 2f, ubz), new Vector3(0.002f, 0.0849f, 0.0437f), "ShelfBlack", false, 0.0006f);
                Box(s, "UpsBracketTop", new Vector3(ubx - 0.0091f, 0.0905f, -0.1268f), new Vector3(0.0177f, 0.002f, 0.0399f), "HammerDark", false, 0.0006f);
                Box(s, "UpsBracketEdge", new Vector3(ubx - 0.0010f, 0.0916f, -0.1268f), new Vector3(0.0018f, 0.0006f, 0.0385f), "HammerLit", false, 0f);
                Box(s, "UpsBracketOuter", new Vector3(ubx - 0.0170f, 0.0795f, -0.1268f), new Vector3(0.002f, 0.024f, 0.0399f), "HammerDark", false, 0.0006f);
                // белая стяжка держит на скобе провода (уточнение заказчика 24.12: не штырь): лента проходит скобу насквозь через прорезь у внутреннего края
                // и охватывает порт USB-удлинителя внутри, замок остаётся снаружи слева (фото 1 и 2, видео 2 и 4,5 с)
                {
                    float tz = ubz - 0.0040f; const float px = -0.0084f, ph = 0.0828f, xa = -0.0174f, xb = 0.0034f, ya = 0.0761f, yb = 0.0892f, br = 0.0022f, bt = 0.0011f;
                    var lo = new List<Vector2>(); var li = new List<Vector2>();
                    void Cor(float cx, float cy, float a0) { for (int k = 0; k <= 5; k++) { float a = (a0 - 18f * k) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var c = new Vector2(cx, cy); lo.Add(c + d * br); li.Add(c + d * (br - bt)); } }
                    lo.Add(new Vector2(xa, (ya + yb) / 2f + 0.0004f)); li.Add(new Vector2(xa + bt, (ya + yb) / 2f + 0.0004f));
                    Cor(xa + br, yb - br, 180f); Cor(xb - br, yb - br, 90f); Cor(xb - br, ya + br, 0f); Cor(xa + br, ya + br, -90f);
                    lo.Add(new Vector2(xa, (ya + yb) / 2f - 0.0004f)); li.Add(new Vector2(xa + bt, (ya + yb) / 2f - 0.0004f)); li.Reverse(); lo.AddRange(li);
                    MeshObj(s, "UpsBracketTie", AdmMeshKit.Plate("ups_tie174", lo.ToArray(), 0.0044f, 'z'), new Vector3(ubx, 0, tz), Quaternion.identity, "Capron", false);
                    Box(s, "UpsBracketTieHead", new Vector3(ubx - 0.0206f, 0.0860f, tz), new Vector3(0.0076f, 0.0054f, 0.0066f), "Capron", false, 0.0013f);
                    Box(s, "UpsBracketTieEnd", new Vector3(ubx - 0.0252f, 0.0868f, tz), new Vector3(0.0022f, 0.0011f, 0.0042f), "Capron", false, 0.0003f);
                    Box(s, "UpsBracketTieSlot", new Vector3(ubx - 0.0012f, 0.0917f, tz), new Vector3(0.0024f, 0.0009f, 0.0042f), "Capron", false, 0f);
                    // удлинитель USB-B, каталог ЗИП T-07212: гнездо лежит внутри скобы лицом к двери и притянуто стяжкой, кабель идёт назад между гофрой и бортом к угловой вилке в XP13 платы
                    var up = new Vector3(ubx + px, ph, tz); var ue = Node("usb_ext", s, up).transform;
                    Box(ue, "PortBody", new Vector3(0, 0, -0.0015f), new Vector3(0.0114f, 0.0114f, 0.0230f), "PlasticBlack", true, 0.0012f);
                    Box(ue, "PortFrame", new Vector3(0, 0, -0.0132f), new Vector3(0.0100f, 0.0098f, 0.0012f), "Zinc", false, 0.0003f);
                    Box(ue, "PortHole", new Vector3(0, 0, -0.0139f), new Vector3(0.0082f, 0.0078f, 0.0003f), "Void", false, 0f);
                    Box(ue, "PortTongue", new Vector3(0, 0.0002f, -0.0141f), new Vector3(0.0056f, 0.0032f, 0.0004f), "White", false, 0f);
                    Cyl(ue, "PortNeck", new Vector3(0, 0, 0.0128f), new Vector3(0.0064f, 0.0064f, 0.0064f), "PlasticBlack", Quaternion.Euler(90, 0, 0));
                    Vector3 Q(float x, float y, float z) => new Vector3(x, y, z) - up;
                    var plg = Q(-0.0396f - 0.0115f, 0.0184f, 0.0919f + 0.0533f);
                    Box(ue, "PlugBody", plg, new Vector3(0.0150f, 0.0112f, 0.0135f), "PlasticBlack", false, 0.0020f);
                    Box(ue, "PlugNeck", plg + new Vector3(-0.0020f, 0, -0.0100f), new Vector3(0.0085f, 0.0085f, 0.0080f), "PlasticBlack", false, 0.0020f);
                    for (int k = 0; k < 3; k++) Cyl(ue, "PlugRib", plg + new Vector3(-0.0020f, 0, -0.0152f - k * 0.0026f), new Vector3(0.0066f - k * 0.0007f, 0.0016f, 0.0066f - k * 0.0007f), "PlasticBlack", Quaternion.Euler(90, 0, 0));
                    MeshObj(ue, "Cable", AdmMeshKit.Tube("usb_ext_cable178", new[] { plg + new Vector3(-0.0020f, 0, -0.0135f), Q(-0.0545f, 0.0190f, 0.1100f), Q(-0.0610f, 0.0240f, 0.0800f), Q(-0.0710f, 0.0350f, 0.0520f), Q(-0.0800f, 0.0510f, 0.0300f), Q(-0.0885f, 0.0620f, 0.0120f), Q(-0.0885f, 0.0670f, -0.0050f),
                        Q(-0.0864f, 0.0730f, -0.0200f), Q(-0.0846f, 0.0790f, -0.0340f), Q(-0.0843f, 0.0815f, -0.0480f), Q(-0.0843f, 0.0820f, -0.0740f), Q(-0.0852f, 0.0815f, -0.0890f), Q(-0.0881f, 0.0815f, -0.1040f), new Vector3(0, 0, 0.0150f), new Vector3(0, 0, 0.0100f) }, 0.0019f, 8, 6), Vector3.zero, Quaternion.identity, "CableBlack", true);
                }
            }
            {   // у левой кромки спереди — молотковая планка 21×60 мм с двумя прямоугольными окнами (фото сверху 21.12, 12:22; видео 2 с)
                float bzc = F + PanelD + 0.0215f; const float bxc = -0.0970f;   // на 13 мм ближе к двери и на 3 мм левее (фото 2 и видео 4,5 с)
                // планка с двумя сквозными окнами 4,3×5,2 мм и прорезями по сгибу: сквозь них виден пол (фото 2 крупно)
                {
                    const float x0 = -0.01025f, x1 = 0.0130f, wa = -0.0030f, wb = 0.0022f, wc = 0.0073f, wd = 0.0064f, hz = 0.0029f, ze0 = -0.04600f, ze1 = 0.03475f; float[] wzs = { -0.0254f, 0.0231f };
                    void Pl(float xa, float xb, float za, float zb, string m = "HammerMid") => Box(s, "SideBracketFront", new Vector3(bxc + (xa + xb) / 2f, 0.0765f, bzc + (za + zb) / 2f), new Vector3(xb - xa, 0.002f, zb - za), m, false, 0f);
                    float zp = ze0;
                    foreach (float wz in wzs) { Pl(x0, wd, zp, wz - hz); Pl(wd, x1, zp, wz - hz, "ShelfBlack"); Pl(x0, wa, wz - hz, wz + hz); Pl(wb, wd, wz - hz, wz + hz); Pl(wd, wc, wz - hz, wz + hz, "ShelfBlack"); zp = wz + hz; }
                    Pl(x0, wd, zp, ze1); Pl(wd, x1, zp, ze1, "ShelfBlack");
                }
                Box(s, "SideBracketFrontWall", new Vector3(bxc + 0.0110f, 0.0710f, bzc - 0.0056f), new Vector3(0.0036f, 0.008f, 0.0807f), "HammerDark", false, 0.0004f);
                // хомутик под винтом — полупрозрачный серый нейлон: круг Ø16 и две полоски к ИБП (фото 1 и 2, видео 6,5 и 14,5 с)
                Cyl(s, "CableClipRing", new Vector3(-0.0024f, 0.0084f, -0.1046f), new Vector3(0.0165f, 0.0020f, 0.0170f), "NylonGrey");
                foreach (float clx in new[] { -0.0093f, 0.0023f }) Box(s, "CableClipStrap", new Vector3(clx, 0.0078f, -0.1139f), new Vector3(0.0072f, 0.0012f, 0.0165f), "NylonGrey", false, 0.0004f);
                Cyl(s, "CableClipWasher", new Vector3(-0.0024f, 0.0098f, -0.1046f), new Vector3(0.0098f, 0.0010f, 0.0098f), "Zinc");
                Cyl(s, "CableClipScrew", new Vector3(-0.0024f, 0.0113f, -0.1046f), new Vector3(0.0058f, 0.0020f, 0.0058f), "Zinc");
            }
            // По фото v5 (вид сверху, v5_drawers_open_ups_psu; mainboard_1_4_installed): за ИБП на дне сервисной зоны лежит
            // главная плата; над ней — чёрная стальная площадка с блоком питания T-120D (лежит плашмя, клеммы к ИБП).
            // Площадка на двух петлях по правой кромке откидывается вправо, как страница книги, и открывает плату.
            // петли БП — по фото сверху 21.12 (12:22) крупно: ось вдоль глубины у правого края БП; на каждом конце белая втулка Ø9 мм, чёрное
            // скруглённое ушко площадки, белая шайба Ø14,5 мм и гайка. Вокруг этой оси площадка с БП и откидывается.
            const float TrayW = 0.1086f, TrayL = 0.2f, TrayY = 0.0535f, AxisY = 0.0880f, trayDy = TrayY - AxisY;
            float tcx = -0.0065f, tcz = 0.1318f - TrayL / 2f, hingeX = 0.0504f;
            var psu = Node("psu", s, new Vector3(hingeX, AxisY, tcz));
            var pc = psu.GetComponent<AdmComponent>();
            pc.motion = MotionKind.Hinge; pc.axis = Vector3.forward; pc.amount = -100f; // левая кромка поднимается и уходит вправо
            pc.removedOffset = new Vector3(-0.06f, 0.2f, 0f);
            var pt = psu.transform;
            Box(pt, "TrayPlate", new Vector3(0.0070f - (TrayW + 0.0070f) / 2f, trayDy, 0), new Vector3(TrayW + 0.0070f, 0.002f, TrayL + 0.010f), "SteelHammer", true, 0.0006f);
            // справа от БП площадка поднята: узкая полка под втулками петель и от неё наклонная стенка вниз — бок БП виден лишь на 6 мм (фото 1 и 2 крупно)
            {
                var a0 = new Vector2(0.0003f, -0.0066f); var a1 = new Vector2(0.0076f, trayDy + 0.0008f); var dv = a1 - a0;
                Box(pt, "TrayShelf", new Vector3(-0.0029f, -0.0072f, 0.0030f), new Vector3(0.0064f, 0.0012f, 0.1780f), "HammerDark", false, 0f);
                Box(pt, "TrayShelfRear", new Vector3(0.0010f, -0.0100f, 0.0975f), new Vector3(0.0142f, 0.0012f, 0.0230f), "ShelfBlack", false, 0f);
                Box(pt, "TraySlope", new Vector3((a0.x + a1.x) / 2f, (a0.y + a1.y) / 2f, 0.0030f), new Vector3(dv.magnitude, 0.0012f, 0.1780f), "HammerLit", false, 0f).transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dv.y, dv.x) * Mathf.Rad2Deg);
                Box(pt, "TrayLip", new Vector3(0.0082f, trayDy + 0.0020f, 0.002f), new Vector3(0.0012f, 0.004f, 0.206f), "ShelfBlack", false, 0f);
            }
            foreach (var (zb, lb, zt, zw, zn) in new[] { (0.1011f, 0.0173f, 0.1106f, 0.1126f, 0.1142f), (-0.0955f, 0.0164f, -0.1048f, -0.1071f, -0.1133f) })
            {
                var ax = Quaternion.Euler(90, 0, 0);
                Cyl(pt, "HingeBush", new Vector3(0, 0, zb), new Vector3(0.0097f, lb, 0.0097f), "White", ax);
                Cyl(pt, "HingeEar", new Vector3(0, 0, zt), new Vector3(0.0150f, 0.0021f, 0.0150f), "HammerDark", ax);
                Box(pt, "HingeEarLeg", new Vector3(0, trayDy / 2f, zt), new Vector3(0.0150f, -trayDy, 0.0021f), "HammerDark", false, 0.0003f);
                Cyl(pt, "HingeWasher", new Vector3(0, 0, zw), new Vector3(0.0148f, 0.0031f, 0.0148f), "White", ax);
                if (zb > 0) Cyl(pt, "HingePinRear", new Vector3(0, 0, zn + 0.0041f), new Vector3(0.0038f, 0.0087f, 0.0038f), "White", ax);
                else Cyl(pt, "HingeNut", new Vector3(0, 0, zn), new Vector3(0.0040f, 0.0064f, 0.0040f), "Zinc", ax);
                Cyl(pt, "HingePinTip", new Vector3(0, 0, zb - Mathf.Sign(zb) * (lb / 2f + 0.0012f)), new Vector3(0.0024f, 0.0024f, 0.0024f), "White", ax);
            }
            // чёрный гладкий настил между каналом и правой стенкой зоны, над платой: стоит с наклоном 50° — у БП выше, у рельса ниже (замечание заказчика 23.12; контуры лунок и кромка на фото 1, 2 и
            // видео 4,5; 6,5 и 14,5 с, 24.12). Два отверстия с шагом 118 мм, под ними на дне винты
            {
                var dt = Group(s, "DeckTilt"); dt.localPosition = new Vector3(0.0776f, 0.0321f, 0f); dt.localRotation = Quaternion.Euler(0, 0, -49.6f);
                const float dx0 = -0.0255f, dx1 = 0.0193f, dz0 = -0.0820f, dz1 = 0.1440f, dhr = 0.0100f, dha = 0.0172f, dhx = 0f; float[] dhz = { -0.0259f, 0.0925f };
                foreach (int side in new[] { -1, 1 })
                {   // лист из двух половин, стык по осям отверстий: у каждой — полукруглые вырезы
                    var dp = new List<Vector2>(); float xe = side < 0 ? dx0 : dx1;
                    dp.Add(new Vector2(xe, dz0)); dp.Add(new Vector2(dhx, dz0));
                    foreach (float hz in dhz)
                        for (int k = 0; k <= 14; k++) { float an = -Mathf.PI / 2f + k / 14f * Mathf.PI; dp.Add(new Vector2(dhx + side * dha * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(an)), 0.9f), hz + dhr * Mathf.Sign(an) * Mathf.Pow(Mathf.Abs(Mathf.Sin(an)), 0.9f))); }
                    dp.Add(new Vector2(dhx, dz1)); dp.Add(new Vector2(xe, dz1));
                    if (side > 0) dp.AddRange(new[] { new Vector2(xe, 0.0599f), new Vector2(0.0150f, 0.0599f), new Vector2(0.0136f, 0.0592f), new Vector2(0.0130f, 0.0578f), new Vector2(0.0130f, 0.0049f), new Vector2(0.0136f, 0.0035f), new Vector2(0.0150f, 0.0028f), new Vector2(xe, 0.0028f) });   // прорезь 57 мм у нижней кромки, рядом с рельсом (T4, видео 4,5 и 6,5 с)
                    MeshObj(dt, "DeckR", AdmMeshKit.Plate("deck_r198" + (side < 0 ? "a" : "b"), dp.ToArray(), 0.0016f, 'y'), Vector3.zero, Quaternion.identity, "ShelfBlack", false);
                }
                Box(s, "DeckFlange", new Vector3(0.0583f, 0.0508f, (dz0 + dz1) / 2f), new Vector3(0.0064f, 0.0010f, dz1 - dz0), "ShelfBlack", false, 0f);   // верхний отгиб под лоток БП: щели между ними нет, платы сбоку не видно (видео 14,5 с)
                Box(dt, "DeckEdge", new Vector3(dx0 + 0.0003f, 0.0009f, (dz0 + dz1) / 2f), new Vector3(0.0007f, 0.0003f, dz1 - dz0), "EdgeGlintDark", false, 0f);   // светлая верхняя кромка
                foreach (float hz in dhz)
                {
                    var rim = new Vector3[41]; for (int k = 0; k <= 40; k++) { float ra = k / 40f * 2f * Mathf.PI; rim[k] = new Vector3(dha * Mathf.Sign(Mathf.Cos(ra)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(ra)), 0.9f), 0.0008f, hz + dhr * Mathf.Sign(Mathf.Sin(ra)) * Mathf.Pow(Mathf.Abs(Mathf.Sin(ra)), 0.9f)); }
                    MeshObj(dt, "DeckHoleRim", AdmMeshKit.Tube("deck_rim198" + (hz > 0f ? "b" : "a"), rim, 0.00025f, 5, 1), Vector3.zero, Quaternion.identity, "EdgeGlintDark", false);
                    // в отверстии видно дно с болтом, левее — две светлые полоски загиба, за ними темнота
                    Box(s, "DeckHoleDark", new Vector3(0.0635f, 0.0070f, hz), new Vector3(0.0160f, 0.0012f, 0.040f), "ShelfBlack", false, 0f);
                    Box(s, "DeckHoleBend", new Vector3(0.0702f, 0.0080f, hz), new Vector3(0.0013f, 0.0010f, 0.040f), "HammerLit", false, 0f);
                    Box(s, "DeckHoleBend", new Vector3(0.0676f, 0.0090f, hz), new Vector3(0.0022f, 0.0030f, 0.040f), "HammerLit", false, 0f);
                    Box(s, "DeckHoleFloor", new Vector3(0.0823f, 0.0070f, hz), new Vector3(0.0215f, 0.0016f, 0.040f), "HammerLit", false, 0f);
                    Cyl(s, "DeckHoleWasher", new Vector3(0.0790f, 0.0081f, hz - 0.0014f), new Vector3(0.0074f, 0.0010f, 0.0074f), "BoltBright");
                    Cyl(s, "DeckHoleBolt", new Vector3(0.0790f, 0.0094f, hz - 0.0014f), new Vector3(0.0044f, 0.0020f, 0.0044f), "Zinc");
                }
            }
            // чёрный гладкий короб между настилом и ИБП, верх 50 мм от дна (фото 2 и видео 6,5 и 14,5 с)
            Box(s, "DeckBox", new Vector3(0.0675f, 0.0288f, -0.1016f), new Vector3(0.0490f, 0.0425f, 0.0347f), "ShelfBlack", false, 0f);
            foreach (float sbz in new[] { -0.1395f, -0.1718f }) Cyl(s, "TraySideScrew", new Vector3(0.0794f, 0.0074f, sbz), new Vector3(0.0066f, 0.0018f, 0.0066f), "Zinc");
            // T-120D 199×98×38 — лежит на площадке, клеммник у торца к ИБП
            var psuBody = Group(pt, "PsuBody");
            psuBody.localPosition = new Vector3(tcx - hingeX, trayDy + 0.001f + 0.019f, 0f);
            psuBody.localScale = new Vector3(1f / InKx, 1f, 1f / InKz);   // T-120D — паспортные 199×98 мм
            BuildPsu(psuBody);
            {
                // провода L (коричневый), N (синий), ⏚ (жёлто-зелёный) от клеммника БП к вводу ИБП на его торце; четвёртый зажим
                // ввода — жёлто-зелёный на корпус зоны (фото 22.12). Координаты — в системе БП (провода откидываются вместе с ним).
                Vector3 pc0 = new Vector3(tcx, TrayY + 0.001f + 0.019f, tcz);
                float upsRear = F + PanelD + UpsL;
                // все провода от клеммника БП — гибкие: один конец на клеммнике (откидывается с БП), другой неподвижен — на вводе ИБП
                // (L, N, ⏚) или во втулке на заднем торце ИБП (выходы); при подъёме площадки провода изгибаются, а не висят в воздухе
                Vector3 cd = new Vector3(0f, 0.75f, 0.66f).normalized;       // провода выходят из зажимов вверх и назад, к БП
                Vector3 clamp(int c) => new Vector3(UpsX - UpsW / 2f + UpsTermX0 + c * UpsTermStep, UpsY + UpsH / 2f - UpsTermDrop - 0.003f, upsRear - 0.0055f);
                Vector3 hub = new Vector3(-0.0226f, 0.0620f, -0.1024f);   // здесь провода сходятся в чёрный жгут
                string[] wCol = { "WireBrown", "Blue", "WireYG", "White", "PlasticBlack", "PlasticBlack", "WireGrey", "PlasticBlack", "Red" };
                for (int k = 0; k < 9; k++)
                {
                    if (k == 7) continue;
                    float x = PsuTermX0 + k * PsuTermStep;
                    var wa = new GameObject("PsuWireA" + k).transform; wa.SetParent(psuBody, false);
                    wa.localPosition = new Vector3(x, -0.0059f, -0.1102f);
                    wa.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.05f, -1f).normalized, Vector3.up);
                    var wb = new GameObject("PsuWireB" + k).transform; wb.SetParent(s, false);
                    wb.localPosition = hub + (k < 3 ? new Vector3((k - 1f) * 0.0024f - 0.0010f, 0.0022f - (k % 2) * 0.0010f, 0.0030f) : new Vector3((k - 5.5f) * 0.0011f + 0.0030f, (k % 2) * 0.0016f, 0f));   // L, N и земля тоже уходят в общий узел (фото 2 крупно)
                    wb.localRotation = Quaternion.LookRotation((k < 3 ? new Vector3(-0.55f, 0.30f, 0.78f) : new Vector3(0.35f, 0.40f, 0.85f)).normalized, Vector3.up);
                    var wgo = new GameObject("PsuWire" + k); wgo.transform.SetParent(s, false);
                    wgo.AddComponent<MeshFilter>();
                    wgo.AddComponent<MeshRenderer>().sharedMaterial = Mat(wCol[k]);
                    var wf = wgo.AddComponent<FlexConduit>(); wf.a = wa; wf.b = wb;
                    wf.radius = k < 3 ? 0.0013f : 0.0012f; wf.ribDepth = 0f; wf.ribPitch = 0.02f; wf.slack = 0.006f; wf.sides = 6;
                    wf.Rebuild();
                    // маркировочная трубка на проводе: жёлтая на L, N и земле, белая на выходах (фото 21.12, 12:22); у +12V провод и так белый
                    if (k == 3) continue;
                    var mgo = new GameObject("PsuWireMark" + k); mgo.transform.SetParent(s, false);
                    mgo.AddComponent<MeshFilter>();
                    mgo.AddComponent<MeshRenderer>().sharedMaterial = Mat(k < 3 ? "WireYellow" : "White");
                    var mf = mgo.AddComponent<FlexConduit>(); mf.a = wa; mf.b = wb; mf.from = k < 3 ? 0.42f : 0.40f; mf.to = k < 3 ? 0.98f : 0.86f;
                    mf.radius = 0.0020f; mf.ribDepth = 0f; mf.ribPitch = 0.02f; mf.slack = wf.slack; mf.sides = 8;
                    mf.Rebuild();
                }
                {   // вводные провода: от пяти зажимов вверх и веером к узлу под передним краем БП, на каждом жёлтая трубка (фото 2 крупно; координаты — от оси головы, мм)
                    Vector3 I(float x, float h, float z) => new Vector3((x + 130f) * 0.001f, h * 0.001f, z * 0.001f);
                    var lines = new (string mat, float s0, float s1, Vector3[] p)[] {
                        ("Blue", 0.52f, 0.90f, new[] { I(-189.0f, 18f, -126f), I(-189.0f, 21f, -121.6f), I(-185.8f, 32f, -115.6f), I(-183.7f, 35f, -111.8f), I(-179.1f, 41f, -101.9f), I(-174.7f, 46f, -94.4f), I(-173.5f, 38f, -83.0f) }),
                        ("WireBrown", 0.52f, 0.90f, new[] { I(-178.4f, 18f, -126f), I(-178.6f, 21f, -121.6f), I(-178.7f, 31f, -116.7f), I(-179.3f, 35.5f, -111.8f), I(-176.4f, 42f, -101.9f), I(-172.9f, 47.5f, -94.4f), I(-171.5f, 39f, -83.0f) }),
                        ("WireYG", 0.50f, 0.90f, new[] { I(-168.0f, 18f, -126f), I(-168.3f, 21f, -121.6f), I(-168.5f, 32f, -115.6f), I(-170.9f, 36f, -111.2f), I(-172.3f, 42f, -103.0f), I(-171.4f, 48f, -95.0f), I(-169.5f, 40f, -83.0f) }),
                        ("Blue", 0.43f, 0.74f, new[] { I(-157.5f, 18f, -126f), I(-157.0f, 21f, -121.6f), I(-155.7f, 31f, -116.7f), I(-157.2f, 34.5f, -112.8f), I(-163.8f, 41f, -105.2f), I(-168.0f, 45f, -100.4f), I(-168.8f, 48f, -95.6f), I(-167.5f, 40f, -83.0f) }),
                        ("WireBrown", 0.36f, 0.72f, new[] { I(-147.0f, 18f, -126f), I(-147.6f, 21f, -121.6f), I(-151.2f, 32f, -115.6f), I(-157.0f, 37.5f, -108.4f), I(-161.6f, 43f, -103.1f), I(-165.4f, 48f, -96.6f), I(-165.5f, 40f, -83.0f) }) };
                    for (int c = 0; c < lines.Length; c++)
                    {
                        MeshObj(s, "AcWireIn" + c, AdmMeshKit.Tube("ups_in205_" + c, lines[c].p, 0.0015f, 8, 6), Vector3.zero, Quaternion.identity, lines[c].mat, false);
                        var dn = Smooth(lines[c].p, 12); int n0 = Mathf.RoundToInt(lines[c].s0 * (dn.Length - 1)), n1 = Mathf.RoundToInt(lines[c].s1 * (dn.Length - 1)); var sub = new Vector3[n1 - n0 + 1]; System.Array.Copy(dn, n0, sub, 0, sub.Length);
                        if (c != 2) { int nf = Mathf.RoundToInt((c < 3 ? 0.235f : 0.20f) * (dn.Length - 1)); var fe = new Vector3[nf + 1]; System.Array.Copy(dn, 0, fe, 0, fe.Length); MeshObj(s, "AcFerrule" + c, AdmMeshKit.Tube("ups_fer205_" + c, fe, 0.0019f, 8, 1), Vector3.zero, Quaternion.identity, "NylonGrey", false); }   // серый обжатый конец входит в зажим сзади, винт зажима открыт (фото 2 крупно)
                        MeshObj(s, "AcSleeveIn" + c, AdmMeshKit.Tube("ups_sl205_" + c, sub, 0.0024f, 8, 1), Vector3.zero, Quaternion.identity, "WireYellow", false);
                    }
                    MeshObj(s, "AcShrink", AdmMeshKit.Tube("ups_shrink205", new[] { I(-168.0f, 19f, -123.1f), I(-168.3f, 22.5f, -120.6f), I(-168.5f, 28f, -117.6f), I(-168.6f, 33f, -114.4f) }, 0.0045f, 8, 5), Vector3.zero, Quaternion.identity, "PlasticBlack", false);   // чёрная термоусадка на земле
                }
            }

            // главная плата ADM MAIN 1.4 — лежит на дне зоны, длинной стороной вдоль глубины. По mainboard_1_4_installed и фото сверху
            // 21.12: RJ45, J2 и J1 — у переднего торца (к ИБП), ряд белых разъёмов — у левой кромки, шильдик со штрихкодом — ближе к заднему
            // торцу; из-под площадки БП плата выходит назад на ≈45 мм. Прежде стояла задом наперёд.
            float mbz = 0.0919f;
            var mb = Node("mainboard", s, new Vector3(0.0104f, 0.0110f, mbz));
            mb.transform.localRotation = Quaternion.Euler(0, -90, 0);   // +x платы — назад, +z — влево
            Box(mb.transform, "Standoffs", new Vector3(0, -0.0015f, 0), new Vector3(0.19f, 0.003f, 0.09f), "PlasticBlack", false, 0.001f);
            Box(mb.transform, "PCB", new Vector3(0f, 0f, -0.0018f), new Vector3(0.20f, 0.003f, 0.1036f), "PcbPurple", true, 0.001f);
            Decal(mb.transform, "PcbTop", new Vector3(0, 0.0017f, -0.0018f), new Vector2(0.20f, 0.1036f), "T_Mainboard", Quaternion.Euler(90, 0, 0));
            // (u от левой кромки, v от заднего торца, мм) → координаты платы
            Vector3 MbP(float u, float v, float up) => new Vector3((100f - v) * 0.001f, up, (50f - u * 1.036f) * 0.001f);
            Box(mb.transform, "MCU", MbP(60, 109, 0.0026f), new Vector3(0.017f, 0.0016f, 0.017f), "PcbBlack", false, 0.0003f);
            // все места — по фото чистой платы 1.4 (mainboard_revisions.jpg): слева направо XP9, XP21, USB XP13, XP2, XP3, XP1, XP5, XP4; по заднему торцу XP20, XP19, XP7
            foreach (var (mu, mv, along, ml) in new[] { (5.5f, 20.6f, false, 18f), (11.5f, 33.7f, false, 12.5f), (5.2f, 61.4f, false, 12.5f), (5.2f, 75.6f, false, 12.5f), (5.2f, 90f, false, 12.5f), (5.2f, 109f, false, 12.5f), (5.2f, 123.3f, false, 12.5f),
                (22.5f, 5.5f, true, 10.5f), (51f, 5f, true, 12.5f), (76f, 4.6f, true, 19f), (92f, 79f, false, 12.5f), (78f, 82.7f, false, 11f), (71.5f, 77f, false, 12.5f), (70f, 145f, false, 12.5f) })
            {   // разъёмы JST: белый корпус, тёмная щель контактов
                Box(mb.transform, "Header", MbP(mu, mv, 0.0047f), along ? new Vector3(0.0058f, 0.0064f, ml * 0.001f) : new Vector3(ml * 0.001f, 0.0064f, 0.0058f), "Cream", false, 0.0004f);   // гнёзда на плате кремовые, вилки белые
                Box(mb.transform, "HeaderSlot", MbP(mu, mv, 0.0080f), along ? new Vector3(0.0026f, 0.0003f, (ml - 2.5f) * 0.001f) : new Vector3((ml - 2.5f) * 0.001f, 0.0003f, 0.0026f), "PlasticDark", false, 0f);
            }
            int swn = 2;
            foreach (var (mu, mv) in new[] { (9.3f, 139.4f), (9.3f, 148.6f), (9.3f, 157.8f), (38.6f, 131.6f) })
            {
                Box(mb.transform, "SW" + swn, MbP(mu, mv, 0.0033f), new Vector3(0.0062f, 0.0032f, 0.0062f), "Zinc", false, 0.0003f);
                Cyl(mb.transform, "SW" + swn++ + "Cap", MbP(mu, mv, 0.0054f), new Vector3(0.0034f, 0.0014f, 0.0034f), "Red");
            }
            Box(mb.transform, "RJ45", MbP(13, 188, 0.0082f), new Vector3(0.021f, 0.0135f, 0.016f), "Zinc", false, 0.0005f);
            foreach (float du in new[] { 40f, 75f })
            {   // фото чистой платы 1.4: чёрный корпус, стальная рамка по лицу, D-образный выступ и две гайки
                Box(mb.transform, "DB9", MbP(du, 192.2f, 0.0078f), new Vector3(0.0156f, 0.0125f, 0.0308f), "PlasticBlack", false, 0.0008f);
                Box(mb.transform, "DB9Plate", MbP(du, 200.6f, 0.0078f), new Vector3(0.0010f, 0.0125f, 0.0308f), "Zinc", false, 0.0003f);
                Box(mb.transform, "DB9Out", MbP(du, 203.6f, 0.0078f), new Vector3(0.0052f, 0.0083f, 0.0165f), "Zinc", false, 0.0012f);
                Box(mb.transform, "DB9Pins", MbP(du, 206.3f, 0.0078f), new Vector3(0.0003f, 0.0062f, 0.0142f), "PlasticDark", false, 0f);
                foreach (float dn in new[] { -12.5f, 12.5f }) Cyl(mb.transform, "DB9Lock", MbP(du + dn, 202.6f, 0.0078f), new Vector3(0.0045f, 0.0034f, 0.0045f), "Zinc", Quaternion.Euler(0, 0, 90));
            }
            var cr = Node("cr2032", mb.transform, MbP(89, 137, 0.004f));
            Box(mb.transform, "UsbXP13", MbP(4.5f, 46.7f, 0.0073f), new Vector3(0.0165f, 0.0115f, 0.0170f), "Zinc", false, 0.0006f);   // гнездо USB-B для ноутбука, смотрит за левую кромку
            foreach (var (cu, cv2, cd, chh, cm) in new[] { (91f, 12.8f, 10f, 12f, "WireYellow"), (76f, 13.2f, 7f, 11f, "PcbBlack") })
            {
                Cyl(mb.transform, "Capacitor", MbP(cu, cv2, 0.0015f + chh * 0.0005f), new Vector3(cd * 0.001f, chh * 0.001f, cd * 0.001f), cm);
                Cyl(mb.transform, "CapacitorTop", MbP(cu, cv2, 0.0016f + chh * 0.001f), new Vector3(cd * 0.00088f, 0.0002f, cd * 0.00088f), "Zinc");
            }
            Box(mb.transform, "Choke", MbP(92, 48.6f, 0.0032f), new Vector3(0.0072f, 0.0035f, 0.0072f), "PcbBlack", false, 0.0008f);
            Cyl(cr.transform, "Cell", Vector3.zero, new Vector3(0.02f, 0.0016f, 0.02f), "Chrome");
            var mc = Node("main_cable", s, new Vector3(-0.0005f, 0.031f, 0.2045f));
            {   // кабельная сборка T-07187 (фото mainboard_1_4_installed, каталог ЗИП): ствол лежит на дне слева от платы и спереди уходит в гофру цепи, от него к каждому
                // занятому разъёму — чёрный отвод, у вилки из него выходят цветные жилы. XP2, XP3 и средние XP11, XP14 свободны, как на фото
                var o = mc.transform.localPosition;
                Vector3 C(float u, float v, float h) => new Vector3(-0.0396f + u * 0.001036f, h * 0.001f, mbz + (100f - v) * 0.001f) - o;   // u — от левой кромки платы, v — от заднего торца, h — от дна, мм
                void Tb(string key, float r, string mat, int seg, params Vector3[] p) => MeshObj(mc.transform, key, AdmMeshKit.Tube("t07187_" + key, p, r, seg, 6), Vector3.zero, Quaternion.identity, mat, false);
                Tb("Trunk", 0.0050f, "Cloth", 12, C(-12f, 34f, 7f), C(-12.5f, 60f, 7f), C(-13f, 110f, 8f), C(-13.5f, 160f, 9f), C(-14.5f, 195f, 13f), C(-17f, 222f, 24f), C(-20f, 243f, 38f), C(-24f, 256f, 50f));
                // отвод: вилка в разъёме (u, v), жилы сверху влево, оболочка до ствола
                void Branch(string n, float u, float v, float eu, float ev, float eh, float r, string[] wires, float len, params Vector3[] sleeve)
                {
                    Box(mc.transform, n + "_Plug", C(u, v, 21.6f), new Vector3(0.0046f, 0.0050f, (len - 1.3f) * 0.001f), "White", false, 0.0004f);
                    for (int k = 0; k < wires.Length; k++)
                    {
                        float w = k - (wires.Length - 1) / 2f;
                        Tb(n + "_W" + k, 0.00055f, wires[k], 5, C(u, v + w * 2.2f, 23.6f), C(u - 0.8f, v + w * 2.2f, 26.4f), C(Mathf.Lerp(u, eu, 0.5f), Mathf.Lerp(v + w * 2.2f, ev + w * 0.7f, 0.5f), Mathf.Max(27.0f, eh + 1.2f)), C(eu + 0.6f, ev + w * 0.7f, eh + 0.3f), C(eu - 2f, ev + w * 0.6f, eh));
                    }
                    Tb(n + "_Sleeve", r, "CableBlack", 10, sleeve);
                }
                string[] w4 = { "White", "WirePink", "WireGrey", "WireMaroon" }, wg = { "Green", "WirePink", "Green", "White" }, w5 = { "Red", "Green", "WireOrange", "WireGrey", "Green" };
                // XP9 PRINT — резерв, стоит пустым (фото 1, видео 4,5 и 6,5 с)
                Branch("XP21", 11.5f, 33.7f, 1f, 33f, 24f, 0.0022f, wg, 12.5f, C(1f, 33f, 24f), C(-4f, 33.5f, 21f), C(-9f, 36.5f, 13f), C(-12.3f, 47f, 7.5f));
                Branch("XP1", 5.2f, 90f, -4f, 88f, 23f, 0.0021f, w4, 12.5f, C(-4f, 88f, 23f), C(-8f, 87f, 20f), C(-11.5f, 93f, 14f), C(-12.8f, 104f, 8.5f));
                Branch("XP5", 5.2f, 109f, -3.5f, 103f, 23f, 0.0021f, new[] { "White", "WirePink" }, 12.5f, C(-3.5f, 103f, 23f), C(-8f, 101.5f, 20f), C(-11.5f, 108f, 14f), C(-13f, 120f, 8.5f));
                Branch("XP4", 5.2f, 123.3f, -4f, 117.3f, 23f, 0.0021f, w4, 12.5f, C(-4f, 117.3f, 23f), C(-8f, 117f, 20f), C(-11.5f, 124f, 14f), C(-13f, 136f, 9f));
                Branch("XP15", 71.5f, 77f, 61f, 74f, 25f, 0.0024f, w5, 12.5f, C(61f, 74f, 25f), C(42f, 68.5f, 26.5f), C(20f, 67.5f, 26.5f), C(1f, 73f, 24.5f), C(-8f, 83f, 17f), C(-13f, 100f, 9f));
                Branch("XP12", 70f, 145f, 59f, 139f, 25f, 0.0024f, w5, 12.5f, C(59f, 139f, 25f), C(40f, 134f, 26f), C(18f, 129.5f, 26f), C(1f, 130f, 24f), C(-8f, 139f, 16.5f), C(-13.3f, 154f, 9.5f));
                // задний ряд: короткие жилы к жгуту у задней стенки
                foreach (var (ru, rn) in new[] { (22.5f, 3), (51f, 2) })
                {
                    Box(mc.transform, "RearPlug", C(ru, 5.4f, 21.6f), new Vector3(0.0092f, 0.0050f, 0.0046f), "White", false, 0.0004f);
                    for (int k = 0; k < rn; k++) { float w = (k - (rn - 1) / 2f) * 2.2f; Tb("Rear" + (int)ru + "_" + k, 0.00055f, k == 1 ? "White" : "WirePink", 5, C(ru + w, 5.4f, 23.6f), C(ru + w, 4.6f, 26.4f), C(ru + w * 0.8f, 0f, 26.2f), C(ru + w * 0.6f, -4f, 21.5f)); }
                }
            }
            Box(mc.transform, "Harness", new Vector3(0.0060f, -0.012f, -0.0055f), new Vector3(0.0770f, 0.007f, 0.010f), "Cloth", true, 0.003f);
            {
                // кабельная сборка ИБП — каталог ЗИП T-07209: плата-переходник 28×24 мм с розеткой DB9 (на J1 главной платы), белый разъём, кабель в чёрной
                // оплётке с белой биркой; второй конец — белый штекер на задней стенке ИБП, у него цветные жилы (фото 21.12, 12:22)
                var j1 = new Vector3(0.0104f + 0.0240f, 0.0188f, mbz - 0.1062f);
                var uc = Node("ups_cable", s, j1).transform;
                Box(uc, "DB9Flange", new Vector3(0, 0, -0.0012f), new Vector3(0.0310f, 0.0125f, 0.0009f), "Zinc", true, 0.0002f);
                Box(uc, "DB9Shell", new Vector3(0, 0, 0.0020f), new Vector3(0.0178f, 0.0092f, 0.0055f), "Zinc", false, 0.0010f);
                foreach (float nutX in new[] { -0.0125f, 0.0125f }) Cyl(uc, "DB9Nut", new Vector3(nutX, 0, -0.0026f), new Vector3(0.0045f, 0.0022f, 0.0045f), "Zinc", Quaternion.Euler(90, 0, 0));
                Box(uc, "AdapterPcb", new Vector3(0, 0.0045f, -0.0078f), new Vector3(0.0285f, 0.0245f, 0.0016f), "PcbBlack", true, 0.0002f);
                Box(uc, "AdapterJst", new Vector3(0.0015f, 0.0105f, -0.0120f), new Vector3(0.0125f, 0.0068f, 0.0070f), "White", false, 0.0004f);
                float upsBack = F + PanelD + UpsL;
                var hb = new Vector3(-0.0226f, 0.0620f, -0.1024f) - j1;                      // здесь к кабелю подходят провода от БП
                var pg = new Vector3(UpsX - UpsW / 2f + 0.0972f, UpsY + UpsH / 2f - 0.0175f, upsBack + 0.0055f) - j1;
                var sEnd = new Vector3(0.0101f, 0.0800f, -0.1169f) - j1;
                MeshObj(uc, "Braid", AdmMeshKit.Tube("ups_cable157", new[] { new Vector3(0.0010f, 0.0100f, -0.0230f), new Vector3(-0.0060f, 0.0050f, -0.0380f), new Vector3(-0.0280f, -0.0020f, -0.0620f), new Vector3(-0.0480f, 0.0060f, -0.0840f),
                    hb + new Vector3(-0.0040f, -0.0090f, 0.0080f), hb, hb + new Vector3(0.0045f, 0.0040f, -0.0078f), hb + new Vector3(0.0117f, 0.0100f, -0.0136f), hb + new Vector3(0.0224f, 0.0160f, -0.0154f), sEnd }, 0.0031f, 10, 8), Vector3.zero, Quaternion.identity, "PlasticBlack", true);
                MeshObj(uc, "Tag", AdmMeshKit.Tube("ups_cable_tag119", new[] { new Vector3(-0.0100f, 0.0032f, -0.0424f), new Vector3(-0.0195f, 0.0000f, -0.0528f) }, 0.0034f, 10, 4), Vector3.zero, Quaternion.identity, "White", false);
                int wi = 0;
                foreach (var wm in new[] { "WireOrange", "WireTeal", "Blue" })
                {
                    float o = (wi - 1) * 0.0022f;
                    MeshObj(uc, "PlugWire" + wi, AdmMeshKit.Tube("ups_plug_wire157_" + wi, new[] { sEnd + new Vector3(-0.0020f, 0, 0), sEnd + new Vector3(0.0045f, 0.0022f, 0.0012f + o * 0.3f), pg + new Vector3(o, 0.0008f, 0.0050f), pg + new Vector3(o, 0, 0.0010f) }, 0.0007f, 6, 6), Vector3.zero, Quaternion.identity, wm, false);
                    MeshObj(uc, "JstWire" + wi, AdmMeshKit.Tube("ups_jst_wire119_" + wi, new[] { new Vector3(0.0015f + o, 0.0105f, -0.0152f), new Vector3(0.0014f + o * 0.7f, 0.0103f, -0.0195f), new Vector3(0.0010f, 0.0100f, -0.0245f) }, 0.0007f, 6, 6), Vector3.zero, Quaternion.identity, wm, false);
                    wi++;
                }
            }
            {
                Vector3 B(float x, float h, float z) => new Vector3((x + 130f) * 0.001f, h * 0.001f, z * 0.001f);
                for (int k = 0; k < 3; k++) MeshObj(s, "BoardWireRed" + k, AdmMeshKit.Tube("board_red159_" + k, new[] { B(-108f, 24f - k * 0.8f, 193.5f - k * 1.5f), B(-101f, 28f - k * 0.8f, 191.8f - k * 1.5f), B(-94f, 26.5f - k * 0.6f, 189.2f - k * 1.4f), B(-88.5f, 19.5f, 185.8f - k * 1.2f) }, 0.0008f, 6, 6), Vector3.zero, Quaternion.identity, "Red", false);
            }
            // DF-PI-06 — кремовая оболочка кабеля (фото 1 и видео 4,5–14,5 с): правый конец загнут петлёй у цепи, один открытый конец торчит вверх у задней стенки,
            // из другого к клеммам концевика выходят тонкие провода; высоты — по четырём ракурсам
            var df = Node("df_pi_06", s, new Vector3(0.04f, 0.034f, 0.190f));
            {
                Vector3 D(float x, float y, float z) => new Vector3(x - 0.04f, y - 0.034f, z - 0.190f);
                // один кабель (пять ракурсов): от проводов концевика вправо, петлёй у цепи обратно влево, у концевика загнут вниз и кончается обрезом
                Vector3 M(float x, float h, float z) => D(x * 0.001f + 0.130f, h * 0.001f, z * 0.001f);
                // путь снят по пяти ракурсам с общей подгонкой (24.12, расхождение до 1,5 мм): прежде у платы он провисал на 17 мм ниже
                MeshObj(df.transform, "Cable", AdmMeshKit.Tube("df_pi_203", new[] { M(-113.4f, 26.6f, 200.6f), M(-107.2f, 27.6f, 201.1f), M(-88.7f, 31.0f, 202.7f), M(-70.1f, 33.9f, 204.0f), M(-60.8f, 36.0f, 201.7f), M(-52.6f, 40.0f, 194.3f), M(-51.0f, 45.0f, 183.7f), M(-59.8f, 50.0f, 174.4f), M(-72.2f, 54.5f, 169.8f), M(-86.6f, 56.0f, 171.8f), M(-106.2f, 53.6f, 185.2f), M(-125.8f, 55.0f, 197.3f), M(-130.9f, 53.0f, 200.2f), M(-132.5f, 46.5f, 199.6f), M(-128.4f, 37.0f, 195.4f), M(-120.4f, 26.6f, 190.1f) }, 0.0028f, 10, 7), Vector3.zero, Quaternion.identity, "Cream", true);
                Box(df.transform, "CableTie", M(-65.8f, 32.5f, 203.0f), new Vector3(0.0036f, 0.0090f, 0.0125f), "White", false, 0.0010f);
            }
            // задняя стенка зоны (чёрная, до ≈62 мм от дна) и на ней — белый концевик толкателем НАЗАД и коническая пружина: обе детали
            // при закрытии упираются в заднюю стенку головы (фото сверху 21.12). Концевик — датчик закрытия сервисной зоны (XP19).
            Box(s, "RearWall", new Vector3(0.0045f, 0.0212f, 0.2090f), new Vector3(0.175f, 0.0295f, 0.002f), "SteelHammer", false, 0.0005f);
            var sz = Node("sens_service_zone", s, new Vector3(-0.0525f, 0.0205f, 0.1972f));
            {
                var sw = sz.transform;
                {   // левый передний угол скруглён и чуть скошен, остальные почти прямые (видео 5,5 с крупно и фото 2)
                    var bp = new List<Vector2> { new Vector2(0.0175f, -0.01275f), new Vector2(0.0175f, 0.0120f), new Vector2(0.0167f, 0.01275f), new Vector2(-0.0167f, 0.01275f), new Vector2(-0.0175f, 0.0120f), new Vector2(-0.0175f, -0.0048f) };
                    for (int k = 0; k <= 6; k++) { float a = (180f + 15f * k) * Mathf.Deg2Rad; bp.Add(new Vector2(-0.0115f + 0.0058f * Mathf.Cos(a), -0.0062f + 0.00655f * Mathf.Sin(a))); }
                    MeshObj(sw, "Body", AdmMeshKit.Plate("svc_switch179", bp.ToArray(), 0.0220f, 'y'), Vector3.zero, Quaternion.identity, "White", true);
                }
                Box(sw, "Flange", new Vector3(0, 0, 0.0138f), new Vector3(0.0400f, 0.0240f, 0.0014f), "White", false, 0.0006f);
                void Press(Transform d, float tip, float len, bool sq)
                {
                    var wp = d.gameObject.AddComponent<WallPress>();
                    wp.drawer = s; wp.drawerScale = 1f / InKz; wp.tip = tip; wp.wall = SafeBack - 0.0035f; wp.length = len; wp.squeeze = sq; wp.home = d.localPosition;
                }
                var plg = Group(sw, "Plunger");
                plg.localPosition = new Vector3(-0.0065f, 0.0015f, 0.0145f);
                Cyl(plg, "Rod", new Vector3(0, 0, 0.0075f), new Vector3(0.0060f, 0.0190f, 0.0060f), "White", Quaternion.Euler(90, 0, 0));
                Cyl(plg, "Tip", new Vector3(0, 0, 0.0178f), new Vector3(0.0046f, 0.0024f, 0.0046f), "White", Quaternion.Euler(90, 0, 0));
                Press(plg, 0.1972f + 0.0145f + 0.0190f, 0.0190f, false);
                for (int k = 0; k < 2; k++)
                {
                    float ferZ = 0.0037f - k * 0.0068f;   // наконечник 23,5 мм: толстая втулка у корпуса и тонкая к проводу (фото 2 крупно)
                    Cyl(sw, "Ferrule" + k, new Vector3(0.0232f, 0.0008f, ferZ), new Vector3(0.0070f, 0.0120f, 0.0070f), "LugRed", Quaternion.Euler(0, 0, 90));
                    Cyl(sw, "FerruleNeck" + k, new Vector3(0.0352f, 0.0008f, ferZ), new Vector3(0.0054f, 0.0125f, 0.0054f), "LugRed", Quaternion.Euler(0, 0, 90));
                    MeshObj(sw, "Wire" + k, AdmMeshKit.Tube("rear_sw157_w" + k, new[] {
                        new Vector3(0.0410f, 0.0008f, ferZ), new Vector3(0.0520f, 0.0022f, ferZ + 0.0014f), new Vector3(0.0620f, 0.0036f, 0.0032f - k * 0.0012f), new Vector3(0.0720f, 0.0050f - k * 0.0010f, 0.0042f - k * 0.0010f) }, 0.0011f),
                        Vector3.zero, Quaternion.identity, k == 0 ? "PlasticBlack" : "White", false);
                }
                foreach (var c in sw.GetComponentsInChildren<Collider>(true)) if (c.gameObject.name != "Body") UnityEngine.Object.DestroyImmediate(c);
                // пружина стальная, к концу сужается: Ø29 → Ø15 мм, свободная длина ≈41 мм
                var spPts = new List<Vector3>();
                const int turns = 5, per = 20; const float sl = 0.0460f;   // пять витков, шаг ≈9 мм (фото 1 и 2, видео 4,5 и 6,5 с)
                for (int k = 0; k <= turns * per; k++)
                {
                    float a = k * 2f * Mathf.PI / per, t01 = k / (float)(turns * per), sr = Mathf.Lerp(0.0145f, 0.0070f, t01);
                    spPts.Add(new Vector3(sr * Mathf.Cos(a), sr * Mathf.Sin(a), sl * t01));
                }
                var spg = Group(s, "PushSpring");
                spg.localPosition = new Vector3(0.0205f, 0.0235f, 0.2100f);
                MeshObj(spg, "Coil", AdmMeshKit.Tube("push_spring157", spPts.ToArray(), 0.0010f, 6, 1), Vector3.zero, Quaternion.identity, "SpringSteel", false);
                Press(spg, 0.2100f + sl, sl, true);
            }

            // защёлка PS-901 ставится только на старые версии АДМ (уточнение заказчика 23.12) — на v5 её нет, геометрии не строим
            Sensor(sz, 6, "service_drawer", SensorWatch.Closed, "XP19");

            // ---- зона валидатора (правый ящик): купюроприёмник с ручкой-козырьком слева, дисплей с клавиатурой справа
            var vd = Node("validator_drawer", _root, new Vector3(hw - ValW / 2f, y0, 0));
            var vdc = vd.GetComponent<AdmComponent>();
            // первый упор (лапка опущена) — 295 мм по фото 1 (на видео 14,5 с — 274 мм), полный ход (лапку подняли) — 322 мм по фото 2:
            // ход снят по кремовому ролику и винтам рамки валидатора
            vdc.motion = MotionKind.Slide; vdc.axis = Vector3.back; vdc.amount = 0.328f; vdc.stopAmount = 0.306f;
            var v = vd.transform;

            // панель — одна литая деталь (AdmPanelData, tools/panels): карман с наклонными стенками, плечи вровень со скосом, канал под
            // рукояткой, окно экрана; снято с v5_front_printer_pax, v5_front_printer_receipt, v5_door_bolts_display. Без швов и срезов углов.
            float L = -ValW / 2f, pcx = L + ValAxisU, xk = L + 0.2023f;   // ось кармана; ось клавиатуры, экрана и клавиш
            const float ShInL = 0.0425f, ShInR = 0.1175f;
            var fpr = MeshObj(v, "FrontPanelRight", AdmMeshKit.Data("val_panel211", AdmPanelData.ValidatorV, AdmPanelData.ValidatorN, AdmPanelData.ValidatorT), new Vector3(L, 0, F), Quaternion.identity, "Panel", true);
            {   // дно кармана между стенками канала у задней кромки чуть выше (0,4 мм) и сходит на нет за 30 мм: на всех трёх фото v5 видны две тонкие черты
                float wx = 37.3f, wh = 0.40f, wl = 30f, wzr = 45.6f, wyr = 72.6f, wk = (72.6f - 43.7f) / 45.6f; float ny = Mathf.Cos(Mathf.Atan(wk)), nz = -Mathf.Sin(Mathf.Atan(wk));
                Vector3 A = new Vector3(-wx, wyr + wh, wzr), Bw = new Vector3(wx, wyr + wh, wzr), Cw = new Vector3(wx, wyr - wl * wk + 0.03f, wzr - wl), Dw = new Vector3(-wx, wyr - wl * wk + 0.03f, wzr - wl);
                float[] V3(params Vector3[] q) { var o3 = new List<float>(); foreach (var e in q) { o3.Add(e.x); o3.Add(e.y); o3.Add(e.z); } return o3.ToArray(); }
                var up = new Vector3(0, ny, nz); var dn = Vector3.down * 0.8f;
                MeshObj(fpr.transform, "PocketRise", AdmMeshKit.Data("pocket_rise180", V3(A, Bw, Cw, Dw, A, A + dn, Dw, Bw, Bw + dn, Cw), V3(up, up, up, up, Vector3.left, Vector3.left, Vector3.left, Vector3.right, Vector3.right, Vector3.right), new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 7, 8, 9 }), new Vector3(0.0824f, 0, 0), Quaternion.identity, "Panel", false);
                foreach (float ls in new[] { -1f, 1f }) Box(fpr.transform, "PocketLine", new Vector3(0.0824f + ls * 0.0374f, (wyr - 13.5f * wk) * 0.001f + 0.00005f, (wzr - 13.5f) * 0.001f), new Vector3(0.00045f, 0.0003f, 0.0318f), "PanelDark", false, 0f).transform.localRotation = Quaternion.Euler(-Mathf.Atan(wk) * Mathf.Rad2Deg, 0, 0);
            }
            float ValXi = pcx + 0.0024f;   // начинка сжата по x от оси зоны — ось валидатора и пьедестала попадает на ось кармана
            float ValX = pcx;                                       // валидатор стоит по центру кармана приёма: щель кармана, вход валидатора и рукоятка — на одной оси
            // Салазки правые (валидатор), каталог ЗИП T-07028 + видео 22.12 (14,5 с): выдвижная часть — две молотковые боковины
            // ≈50 мм высотой и ≈350 мм длиной (под рельсы 2×350, T-06949) с загибом внутрь снизу, сзади — короб-рамка над
            // задним концом валидатора; дна нет (под валидатором неподвижный пьедестал). На правой боковине — белая стяжка.
            {
                float sz0 = F + 0.046f, sz1 = F + PanelD + 0.354f, szc = (sz0 + sz1) / 2f;
                foreach (var (sxp, inw) in new[] { (ValX - 0.06645f, 1f), (ValX + 0.0715f, -1f) })
                {
                    if (inw < 0f) Box(v, "ValSide", new Vector3(sxp, 0.0345f, szc), new Vector3(0.0025f, 0.0630f, sz1 - sz0), "HeadInside", true, 0f);
                    else
                    {   // левая боковина притянута четырьмя винтами вплотную к корпусу валидатора: спереди она 52 мм от дна, над ней виден бок валидатора; сзади, где загиб над рельсом, — 66 мм; кончается на −292 мм (фото 2, каталог T-06767)
                        const float szA = -0.2925f, szM = -0.0482f;
                        Box(v, "ValSide", new Vector3(sxp, 0.0275f, (szA + szM) / 2f), new Vector3(0.0026f, 0.0490f, szM - szA), "HammerLit", true, 0f);
                        Box(v, "ValSideRear", new Vector3(sxp, 0.0345f, (szM + sz1) / 2f), new Vector3(0.0026f, 0.0630f, sz1 - szM), "HammerLit", true, 0f);
                        Box(v, "ValSideFrontBlack", new Vector3(sxp + 0.0004f, 0.0275f, (sz0 + szA) / 2f), new Vector3(0.0017f, 0.0490f, szA - sz0), "ShelfBlack", false, 0f);
                    }
                    Box(v, "ValSideFlange", new Vector3(sxp + inw * 0.005f, 0.0043f, szc), new Vector3(0.01f, 0.0025f, sz1 - sz0), "HeadInside", false, 0.0006f);
                }
                // правая боковина загнута наружу по верху: молотковая полоса 16,5 мм от −47,5 до −291,5 (видео 11 и 14,5 с), в ней два окошка, поперёк неё белая стяжка (пять ракурсов сошлись)
                Box(v, "ValSideTop", new Vector3(ValX + 0.0804f, 0.0660f, -0.1662f), new Vector3(0.0140f, 0.0025f, 0.2475f), "HammerMid", false, 0f);
                Box(v, "ValSideTopEdge", new Vector3(ValX + 0.0879f, 0.0608f, -0.1662f), new Vector3(0.0012f, 0.0110f, 0.2475f), "ShelfBlack", false, 0f);   // наружный край загнут вниз — на кадрах тёмная полоса
                Box(v, "ValSideRim", new Vector3(ValX + 0.0717f, 0.0661f, 0.0045f), new Vector3(0.0010f, 0.0004f, 0.0170f), "EdgeGlint", false, 0f);   // светлая кромка боковины рядом с плитой датчиков (видео 2; 11 и 14,5 с)
                foreach (var (hx4, hz4) in new[] { (0.0806f, -0.0565f), (0.0785f, -0.2732f) }) Box(v, "ValSideTopHole", new Vector3(ValX + hx4, 0.0674f, hz4), new Vector3(0.0038f, 0.0003f, 0.0043f), "Void", false, 0f);
                // стяжка на уголке: из отверстия к наружной кромке, замок снаружи (v5_top_zones_full_out крупно)
                Box(v, "ValSideTieHole", new Vector3(ValX + 0.0770f, 0.0674f, -0.1659f), new Vector3(0.0038f, 0.0003f, 0.0044f), "Void", false, 0f);
                Box(v, "ValSideTie", new Vector3(ValX + 0.0815f, 0.0682f, -0.1659f), new Vector3(0.0095f, 0.0013f, 0.0036f), "Capron", false, 0.0004f);
                Box(v, "ValSideTieHead", new Vector3(ValX + 0.0888f, 0.0676f, -0.1661f), new Vector3(0.0062f, 0.0046f, 0.0072f), "Capron", false, 0.0009f);
                // левая боковина снаружи: четыре винта с полукруглой головкой через 70 мм (фото 2 крупно)
                foreach (float hz5 in new[] { -0.0711f, -0.1402f, -0.2088f, -0.2791f }) Cyl(v, "ValSideScrew", new Vector3(ValX - 0.0688f, 0.0431f, hz5), new Vector3(0.0074f, 0.0022f, 0.0074f), "Zinc", Quaternion.Euler(0, 0, 90));
                // спереди левая боковина отогнута наружу за концом рельса и спускается под панель — чёрный уголок (фото 2 крупно)
                MeshObj(v, "ValSideTab", AdmMeshKit.Plate("val_side_tab180", Mm(2.6f, -291.4f, 13.3f, -291.4f, 13.3f, -305.5f, 10.4f, -307.6f, 2.6f, -300.8f), 0.0016f, 'y'), new Vector3(-0.1215f, 0.0400f, -0.0014f), Quaternion.identity, "ShelfBlack", false);
                MeshObj(v, "ValSideTabGlint", AdmMeshKit.Tube("val_tab_glint180", new[] { new Vector3(-0.1189f, 0.0409f, -0.2914f), new Vector3(-0.1189f, 0.0409f, -0.3008f), new Vector3(-0.1111f, 0.0409f, -0.3076f), new Vector3(-0.1082f, 0.0409f, -0.3055f) }, 0.0004f, 5, 2), new Vector3(0, 0, -0.0014f), Quaternion.identity, "EdgeGlint", false);
                Box(v, "ValSideTabDrop", new Vector3(-0.1150f, 0.0338f, -0.3056f), new Vector3(0.0099f, 0.0120f, 0.0012f), "ShelfBlack", false, 0f).transform.localRotation = Quaternion.Euler(0, 40.9f, 0);
                Box(v, "ValSideTabFill", new Vector3(-0.1073f, 0.0516f, -0.3110f), new Vector3(0.0120f, 0.0012f, 0.0320f), "Void", false, 0f);   // под вырезом панели виден чёрный лист, а не пол
                MeshObj(v, "ValSideTabLow", AdmMeshKit.Plate("val_side_tabl180", Mm(9.6f, -305f, 15.6f, -305f, 15.6f, -321.8f, 9.6f, -314.5f), 0.0016f, 'y'), new Vector3(-0.1215f, 0.0360f, 0), Quaternion.identity, "ShelfBlack", false);
                // левая боковина рядом с плитой валидатора отогнута наружу над рельсом: полоса 11×98 мм с двумя вырезами слева (пять ракурсов сошлись: высота 65, от −47,5 до +50)
                MeshObj(v, "ValSideFlangeL", AdmMeshKit.Plate("val_side_flange162", Mm(-1.7f, -48.2f, 8.8f, -48.2f, 8.8f, 50.2f, -2.0f, 50.2f, -1.9f, 27.5f, 2.3f, 24.0f, 2.3f, 10.5f, -1.7f, 7.0f, -1.5f, -23.5f, 2.4f, -28.0f, 2.4f, -36.0f, -1.6f, -39.5f), 0.0020f, 'y'), new Vector3(-0.1215f, 0.0652f, 0), Quaternion.identity, "HammerDark", false);
                // неподвижная стенка головы за дисплейной частью панели — утоплена на 2,5 см (разметка заказчика 22.12); УЗО на ней
                // лицом вровень с проёмом: справа от зоны валидатора, от стенки зоны до правого
                // борта, на всю высоту головы. При выдвинутой зоне внутрь головы не видно (замечание заказчика 22.12).
                // По фото сверху 22.12 это передняя стенка короба с УЗО: короб от +170 мм до правого борта, задняя стенка
                // короба — у передней стенки паза, на ≈128 мм дальше; левее короба проходит подвижная ветвь кабель-цепи валидатора.
                float wx0 = 0.1726f, wx1 = hw - 0.0032f, wzF = -0.2940f, wzB = -0.1460f, wzO = -0.1635f;   // wzO — задняя кромка проёма (фото 1 и видео 2 с дали −166,5 и −165,7)
                // в стенке — окно под лицевой выступ УЗО (36×45 мм): корпус за стенкой, наружу выходит только выступ с рычажками
                {
                    float wxa = 0.2305f - 0.0185f, wxb = wx1, wy0 = y0 + 0.0005f, wy1 = y0 + HeadH - 0.0125f, wya = y0 + 0.0490f - 0.0235f, wyb = wya + 0.047f;   // окно под лицевой выступ УЗО 36×45 мм
                    MeshObj(_root, "HeadInnerWallR", AdmMeshKit.Plate("head_inner_wall177", new[] { new Vector2(wx0, wy0), new Vector2(wxb, wy0), new Vector2(wxb, wya), new Vector2(wxa, wya), new Vector2(wxa, wyb), new Vector2(wxb, wyb), new Vector2(wxb, wy1), new Vector2(wx0, wy1) }, 0.003f, 'z'), new Vector3(0, 0, wzF), Quaternion.identity, "HeadInside", true);   // один лист, без швов у окна
                }
                // стенка у борта загнута назад и прижата к нему: сбоку между стенкой и бортом нет щели (замечание заказчика 24.12); в верхнем углу винт (фото v5_top_zones_full_out)
                Box(_root, "HeadInnerWallRFold", new Vector3(wx1 - 0.0004f, y0 + (HeadH - 0.0120f) / 2f, (wzF - 0.0015f - 0.2700f) / 2f), new Vector3(0.0014f, HeadH - 0.0130f, -0.2700f - wzF + 0.0015f), "HeadInside", false, 0f);
                Cyl(_root, "WallRivnut", new Vector3(0.2414f, y0 + 0.0980f, wzF - 0.0016f), new Vector3(0.0070f, 0.0006f, 0.0070f), "Zinc", Quaternion.Euler(90, 0, 0)); Cyl(_root, "WallRivnutHole", new Vector3(0.2414f, y0 + 0.0980f, wzF - 0.0020f), new Vector3(0.0036f, 0.0003f, 0.0036f), "Void", Quaternion.Euler(90, 0, 0));
                Box(_root, "UzoBoxBack", new Vector3((UzoBoxX0 + hw - 0.01f) / 2f, y0 + HeadH / 2f, wzB), new Vector3(hw - 0.01f - UzoBoxX0, HeadH - 0.02f, 0.003f), "HeadInside", true, 0.001f);
                // сверху короб обрамлён отбортовкой (видео 22.12, фото 1): сзади ≈20 мм, слева ≈10 мм; справа — отбортовка борта, спереди — поперечина
                float ry = y0 + HeadH - 0.0087f;
                Box(_root, "UzoBoxRimBack", new Vector3((UzoBoxX0 + hw - 0.01f) / 2f, ry, (wzO + wzB + 0.0045f) / 2f), new Vector3(hw - 0.01f - UzoBoxX0, 0.002f, wzB + 0.0045f - wzO), "HeadTop", false, 0.0005f);
                // слева короб закрывает тонкая стенка во всю высоту (верхняя кромка x 186 на 97 мм — три ракурса), от неё влево отогнута полка на 46,5 мм от дна: на ней два винта
                // (шесть ракурсов сошлись до 1,5 мм)
                {
                    const float lx0 = 0.1618f, lx1 = 0.1846f, lz0 = -0.2915f, lz1 = -0.1410f, lh = 0.0465f;
                    Box(_root, "UzoLedge", new Vector3((lx0 + lx1) / 2f, y0 + lh - 0.0008f, (lz0 + lz1) / 2f), new Vector3(lx1 - lx0, 0.0015f, lz1 - lz0), "HammerDark", false, 0f);
                    Box(_root, "UzoLedgeEnd", new Vector3((lx0 + lx1) / 2f, y0 + lh / 2f - 0.0008f, lz1 - 0.0010f), new Vector3(lx1 - lx0, lh - 0.0025f, 0.0015f), "HeadInside", false, 0f);
                    Box(_root, "UzoLedgeSide", new Vector3(lx0 + 0.0006f, y0 + lh / 2f - 0.0008f, (lz0 + lz1) / 2f), new Vector3(0.0012f, lh - 0.0025f, lz1 - lz0), "HeadInside", false, 0f);
                    Box(_root, "UzoBoxSide", new Vector3(0.1852f, y0 + 0.0487f, (lz0 - 0.1460f) / 2f), new Vector3(0.0013f, 0.0965f, -0.1460f - lz0), "HeadTop", false, 0f);
                    Box(_root, "UzoBoxSideFoot", new Vector3(0.1842f, y0 + lh + 0.0006f, (lz0 - 0.1460f) / 2f), new Vector3(0.0010f, 0.0014f, -0.1465f - lz0), "Void", false, 0f);
                    Box(_root, "UzoBoxSideEdge", new Vector3(0.1852f, y0 + 0.0971f, (lz0 - 0.1460f) / 2f), new Vector3(0.0009f, 0.0003f, -0.1465f - lz0), "EdgeGlint", false, 0f);
                    foreach (float lsz in new[] { -0.1714f, -0.2574f })
                        PanScrew(_root, "UzoLedgeScrew", new Vector3(0.1756f, y0 + lh, lsz), 0.0068f, lsz * 900f);
                }
            }
            // тёмная щель под рукояткой (в глубине — вход валидатора)
            Box(v, "BanknoteSlot", new Vector3(L + (ShInL + ShInR) / 2f, 0.0755f, F + PanelD - 0.001f), new Vector3(ShInR - ShInL, 0.0055f, 0.002f), "Void", false, 0.0003f);
            {   // рельефный знак ⏏ на дне кармана: по оси, 26,5×18,6 мм, центр 30,8 мм от губы вдоль дна
                float fa = Mathf.Atan2(0.0726f - 0.0437f, 0.0456f), ft = 0.0308f;
                Decal(v, "InsertArrow", new Vector3(L + 0.0824f, 0.0437f + ft * Mathf.Sin(fa) + 0.0003f * Mathf.Cos(fa), F + ft * Mathf.Cos(fa) - 0.0003f * Mathf.Sin(fa)), new Vector2(0.0265f, 0.0186f), "T_Arrow", Quaternion.Euler(90f - fa * Mathf.Rad2Deg, 0, 0), true);
            }
            // шильдики со штрихкодом внизу наружных боков обеих панелей: 42×10 мм, 11…53 мм от лица, 10…20 мм от низа (номера условные)
            Decal(v, "SideBarcode", new Vector3(ValW / 2f + 0.0003f, 0.0100f, F + 0.0385f), new Vector2(0.043f, 0.020f), "T_SideBarcode", Quaternion.Euler(0, -90, 0));   // справа наклейка у самого низа боковины (v5_door_bolts_display)
            Decal(s, "SideBarcode", new Vector3(pl - 0.0003f, 0.0155f, F + 0.0330f), new Vector2(0.043f, 0.020f), "T_SideBarcode", Quaternion.Euler(0, 90, 0));   // слева тоже у низа (v5_top_view крупно)
            // надпись MONIRON на корпусе убрана по просьбе заказчика
            // клавиатура — тёмная вставка 87×64 мм на поясе; клавиши 15×13 мм, шаг 20,8 мм, ряды 56 / 37,6 / 19,4 мм от низа
            Decal(v, "Keypad", new Vector3(xk, 0.0347f, F - 0.0004f), new Vector2(0.087f, 0.064f), "T_KeypadV5");
            // экран в утопленном окне 70,8×38,8 мм (центр 54 мм по склону), рамка-накладка 83,7×53 мм, под ней 4 клавиши (центр 12 мм): три фото спереди и три кадра сверху
            var disp = Node("display_module", v, SlopeAt(xk + 0.0004f, 0.0540f));
            disp.transform.localRotation = Quaternion.Euler(SlopeDeg, 0, 0);
            Decal(disp.transform, "ScreenPanel", new Vector3(-0.0004f, -0.0003f, -0.0003f), new Vector2(0.0837f, 0.053f), "T_ScreenPanel", null, true);
            // графический ЖК 128×64 (3″): точечный шрифт рисует DisplayScreen → LcdRenderer
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Screen";
            screen.transform.SetParent(disp.transform, false);
            screen.transform.localPosition = new Vector3(0, 0, 0.0009f);
            screen.transform.localScale = new Vector3(0.0708f, 0.0388f, 1f);
            UnityEngine.Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.GetComponent<Renderer>().sharedMaterial = Mat("Screen");
            screen.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AddScreen(disp.transform, screen.GetComponent<Renderer>());
            // клавиши панели: 4 белые кнопки на грани под экраном (утапливаются при нажатии) и цифровая клавиатура на поясе
            var mach = _root.GetComponent<AdmMachine>();
            string[] bk = { "play", "stop", "left", "right" }, bi = { "play", "stop", "lt", "gt" };
            float[] bx = { -0.0309f, -0.0103f, 0.0103f, 0.0309f };
            for (int i = 0; i < 4; i++)
            {
                var cap = Box(disp.transform, "Btn_" + bk[i], new Vector3(bx[i], -0.0420f, -0.0008f), new Vector3(0.0162f, 0.0122f, 0.004f), "KeyLit", true, 0.0015f);   // клавиши с подсветкой (фото display_terminal_not_ready)
                Decal(cap.transform, "Icon", new Vector3(0, 0, -0.00205f), new Vector2(0.0105f, 0.0105f), "T_Btn_" + bi[i], null, true);
                var pb = cap.AddComponent<PanelButton>(); pb.machine = mach; pb.key = bk[i]; pb.cap = cap.transform;
            }
            string[,] keys = { { "1", "2", "3", "up" }, { "4", "5", "6", "down" }, { "7", "8", "9", "0" } };
            float[] kxs = { -0.0312f, -0.0104f, 0.0104f, 0.0312f }, kys = { 0.056f, 0.0376f, 0.0194f };   // ряды — от низа пояса (фото спереди v5)
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    var kgo = new GameObject("Key_" + keys[r, c]);
                    kgo.transform.SetParent(v, false);
                    kgo.transform.localPosition = new Vector3(xk + kxs[c], kys[r], F - 0.002f);
                    var kc = kgo.AddComponent<BoxCollider>(); kc.size = new Vector3(0.0165f, 0.0145f, 0.004f);
                    var kb = kgo.AddComponent<PanelButton>(); kb.machine = mach; kb.key = keys[r, c];
                }
            // под рукояткой пол кармана уходит назад до щели приёма (5 мм) и темнеет к ней (v5_front_printer_receipt крупно)
            Decal(v, "PocketShade", new Vector3(L + 0.0824f, 0.0731f, F + 0.0762f), new Vector2(0.0985f, 0.0602f), "T_PocketShade", Quaternion.Euler(90, 0, 0)).GetComponent<Renderer>().sharedMaterial = Mat("PocketShade");
            // приёмник купюр: тап по карману при внесении — банкнота
            var noteGo = new GameObject("BanknoteEntry");
            noteGo.transform.SetParent(v, false);
            noteGo.transform.localPosition = new Vector3(pcx, 0.070f, F + 0.024f);
            noteGo.AddComponent<BoxCollider>().size = new Vector3(0.12f, 0.045f, 0.036f);
            var nb = noteGo.AddComponent<PanelButton>(); nb.machine = mach; nb.key = "note";

            // валидатор — вплотную за лицевой панелью (фото v5_drawers_open_ups_psu: зазора между панелью и валидатором нет)
            var val = Node("validator", v, new Vector3(ValXi, 0.0545f, F + PanelD + 0.002f + 0.15f + ValExt));   // верх крышки 93,5 мм от дна головы (два фото сверху вместе, поправка по поперечине)
            val.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.22f, -0.1f);
            var vlid = BuildValidator(val.transform);
            {
                // серая рукоятка валидатора на переднем конце крышки тракта: выходит вперёд над карманом приёма и чуть выше
                // верха головы (тот же профиль, что раньше стоял на панели). Профиль задан в координатах зоны v — переводим в крышку.
                var o = val.transform.localPosition + vlid.localPosition;
                // цельная рукоятка: верх и скос вровень с панелью, под нижней кромкой скоса грань уходит назад вниз к щели приёма
                var hgo = MeshObj(vlid, "Handle", AdmMeshKit.Data("val_handle180", AdmPanelData.HandleV, AdmPanelData.HandleN, AdmPanelData.HandleT, -1), new Vector3(0.0824f - ValAxisU - (ValXi - ValX), -o.y, F - o.z), Quaternion.identity, "Panel", true);
                MeshObj(hgo.transform, "HandleBack", AdmMeshKit.Data("val_handle180b", AdmPanelData.HandleV, AdmPanelData.HandleN, AdmPanelData.HandleT, 1), Vector3.zero, Quaternion.identity, "ShelfBlack", false);
                Box(hgo.transform, "HandleBackDark", new Vector3(0, 0.1080f, 0.1050f), new Vector3(0.0964f, 0.0130f, 0.0004f), "ShelfBlack", false, 0f);   // под нижней кромкой рукоятки сзади темно, а не просвет на пол
                // шов между рукояткой и плечами — тонкая чёрная черта (фото 1 и 2, видео)
                foreach (float hs in new[] { -1f, 1f }) MeshObj(hgo.transform, "HandleSeam", AdmMeshKit.Plate("handle_seam180", new[] { new Vector2(0.1065f, 0.1184f), new Vector2(0.0782f, 0.1184f), new Vector2(0.0660f, 0.1106f), new Vector2(0.1065f, 0.1106f) }, 0.0004f, 'x'), new Vector3(hs * 0.04845f, 0, 0), Quaternion.identity, "Void", false);
            }

            // пьедестал — НЕПОДВИЖЕН в голове (видео 22.12, 13,5–14,5 с; фото v5_validator_sensor_latch_pedestal): чёрный пластиковый
            // лоток с гребёнками по бокам и винтами, на нём жёлто-зелёная голографическая пломба MONIRON (на видео — «зелёное
            // окошко»); сзади — рамка каретки с шестернёй слева. Валидатор с рамкой при выдвижении уезжает над ним.
            // длина по каталогу ЗИП T-07018 (пьедестал ≈26 см + каретка ≈4 см): передний конец уходит под панель зоны
            // по видео 22.12 (12,5–13,5 с, вид сверху): пломба ≈−0,12…−0,13, задняя кромка рамки каретки ≈0 — пьедестал на 26 мм
            // дальше назад, чем стоял; передний конец остаётся под задним краем панели
            var ped = Node("pedestal", _root, new Vector3(PedAxisX, y0 - 0.0045f, -0.1901f));
            ped.transform.localScale = new Vector3(1.07f, 1f, 1.05f);   // размеры сняты, когда лоток считался на 27 мм ближе к камере; по винтам на семи ракурсах он на 7 % шире и на 5 % длиннее
            ped.GetComponent<AdmComponent>().removedOffset = new Vector3(0, 0.30f, 0f);
            Box(ped.transform, "Base", new Vector3(0f, -0.0022f, 0.0033f), new Vector3(0.119f, 0.0106f, 0.2004f), "PlasticGloss");
            // верх лотка — плита с четырьмя настоящими пазами: овал 8×11,7 мм с заглублением 2,4 мм под головку винта и сквозная прорезь 4,8×8,2 (v5_pedestal_top и ЗИП T-07001 крупно)
            const float PsL = -0.0248f, PsR = 0.0252f, PsF = -0.0848f, PsM = 0.0404f, PcX = 0.0060f, PcZ = 0.0075f, PzA = -0.0969f, PzB = 0.1035f;
            var pch = new List<Vector2>(); foreach (float pz in new[] { PsF, PsM }) foreach (float px in new[] { PsL, PsR }) pch.Add(new Vector2(px, pz) * 1000f);
            MeshObj(ped.transform, "BaseTop", OvalPlate("ped_plate196", -59.5f, 59.5f, PzA * 1000f, PzB * 1000f, new[] { PsL * 1000f, PsR * 1000f }, new[] { PsF * 1000f, PsM * 1000f }, PcX * 1000f, PcZ * 1000f, false), new Vector3(0, 0.0075f, 0), Quaternion.identity, "PlasticGloss", true);
            foreach (var pq in pch) MeshObj(ped.transform, "PedSlotCell", OvalPlate("ped_recess196", 0, 0, 0, 0, null, null, 0, 0, true), new Vector3(pq.x * 0.001f, 0.0075f, pq.y * 0.001f), Quaternion.identity, "BagShade", false);
            // бортики под валидатор — выступают над полом лотка на 7 мм: внутренняя стенка 2 мм, за ней сквозной паз 4 мм, поделённый рёбрами через ≈19 мм,
            // наружная стенка ниже; к каретке паз кончается и бортик сплошной (v5_carriage_jam_banknote крупно, v5_pedestal_top, ЗИП T-07001)
            foreach (float sgx in new[] { -1f, 1f })
            {
                void Rl(string n, float xa, float xb, float ya, float yb, float za, float zb, string m, float r) =>
                    Box(ped.transform, n, new Vector3(sgx * (xa + xb) / 2f, (ya + yb) / 2f, (za + zb) / 2f), new Vector3(xb - xa, yb - ya, zb - za), m, false, r);
                // места сняты с фото 1 (21.12, сверху): внутренняя стенка 41,5–43, паз до 47,1, наружная до 51,1; паз −72…+69,5, рёбра через 20,3 мм
                float nose = sgx > 0f ? -0.0815f : -0.0748f;
                Rl("RailWall", 0.0415f, 0.0430f, 0.0065f, 0.0145f, -0.0725f, 0.1030f, "PlasticGloss", 0.0005f);
                Rl("RailWallOut", 0.0471f, 0.0511f, 0.0065f, 0.0122f, -0.0725f, 0.1030f, "PlasticGloss", 0.0005f);
                                Rl("RailSolid", 0.0428f, 0.0473f, 0.0065f, 0.0143f, 0.0695f, 0.1028f, "PlasticGloss", 0.0005f);
                Rl("RailNose", 0.0416f, 0.0508f, 0.0065f, 0.0138f, nose, -0.0718f, "PlasticGloss", 0.0010f);
                foreach (float rz in new[] { 0.0502f, 0.0291f, 0.0086f, -0.0114f, -0.0318f, -0.0512f }) Rl("RailRib", 0.0429f, 0.0472f, 0.0070f, 0.0132f, rz - 0.0008f, rz + 0.0008f, "PlasticGloss", 0.0002f);
                Rl("ClipSocket", 0.0340f, 0.0410f, 0.0075f, 0.0079f, 0.0986f, 0.1034f, "PcbBlack", 0f); Rl("Clip", 0.0355f, 0.0395f, 0.0070f, 0.0105f, 0.0990f, 0.1016f, "PlasticBlack", 0.0004f);
            }
            Decal(ped.transform, "Seal", new Vector3(-0.0266f, 0.0084f, 0.0355f), new Vector2(0.0604f, 0.0195f), "T_ValSeal", Quaternion.Euler(90, 89f, 0), true);   // место, размер и поворот — по фото 1 (21.12); пломбу клеят от руки, на фото замятия она другая и повёрнута наоборот
            foreach (var sp in new[] { new Vector3(-0.0313f, -0.0759f, 0.0058f), new Vector3(0.0321f, -0.0760f, 0.0058f), new Vector3(-0.0243f, 0.0966f, 0.0054f), new Vector3(0.0247f, 0.0966f, 0.0054f) })
            {   // головка полукруглая, со шлицем
                MeshObj(ped.transform, "PedDome", AdmMeshKit.Lathe("ped_dome134", new[] { new Vector2(0.5f, 0f), new Vector2(0.49f, -0.10f), new Vector2(0.42f, -0.22f), new Vector2(0.28f, -0.31f), new Vector2(0.0001f, -0.35f) }, 28), new Vector3(sp.x, 0.0075f, sp.y), Quaternion.Euler(90, 0, 0), "Zinc", false).transform.localScale = Vector3.one * sp.z;
                foreach (float qa in new[] { 25f, 115f }) Box(ped.transform, "PedDomeSlot", new Vector3(sp.x, 0.0075f + sp.z * 0.345f, sp.y), new Vector3(sp.z * 0.50f, 0.0003f, sp.z * 0.12f), "Void", false, 0f).transform.localRotation = Quaternion.Euler(0, qa, 0);
            }
            // овальные отверстия 7,8×11,8 мм вдоль лотка с приподнятым ободком, в них крепёжные винты Ø7 с крестом: два у переднего края и правый посередине;
            // левый средний закрыт пломбой (v5_carriage_jam_banknote крупно, v5_pedestal_top, ЗИП T-07001)
            // винт сидит в середине паза, головка утоплена вровень с плитой; со снятого пьедестала винты вынуты — пазы пустые
            var pfix = Group(ped.transform, "PedFix"); pfix.gameObject.AddComponent<HideWhenMoved>().target = ped.transform;
            foreach (var (ox, oz) in new[] { (PsL, PsF), (PsR, PsF), (PsR, PsM) })
            {
                PanScrew(pfix, "PedFixHead", new Vector3(ox, 0.0064f, oz), 0.0074f, 8f + ox * 900f);
                pfix.GetChild(pfix.childCount - 1).localScale = new Vector3(1f, 0.55f, 1f);   // головка плоская (v5_carriage_jam_banknote крупно)
            }
            // шесть круглых следов литья Ø4 мм
            foreach (float mz in new[] { 0.0700f, -0.0010f, -0.0615f }) foreach (float mx in new[] { -0.0338f, 0.0342f }) Cyl(ped.transform, "PedMark", new Vector3(mx, 0.00755f, mz), new Vector3(0.0044f, 0.0003f, 0.0044f), "PlasticBlack");
            // каретка пьедестала (T-07002) — чёрная пластиковая рамка ≈34 мм вдоль у заднего края лотка: спереди тёмный проём,
            // сзади поперечная зубчатая гребёнка; сразу за ней — концевик положения валидатора (фото 1 сверху 21.12, видео 22.12
            // 13–14,5 с). Отдельного корпуса позади пьедестала нет — в сборке 110 там стояла коробка 130×80×50, закрывавшая
            // шпильку заземления и жёлтый знак (на фото они видны открыто) — убрана.
            var car = Node("carriage", ped.transform, new Vector3(0.0010f, 0f, 0.1094f));
            {   // мм: x — от оси, z — от петлевой щели назад (v5_validator_pos_sensor_chains крупно)
                var ct2 = car.transform; void C(string n, float xa, float xb, float ya, float yb, float za, float zb, string m, float r = 0.0003f, bool col = false) => Box(ct2, n, new Vector3((xa + xb) / 2f, (ya + yb) / 2f, (za + zb) / 2f) * 0.001f, new Vector3(xb - xa, yb - ya, zb - za) * 0.001f, m, col, r);
                C("Tray", -48.5f, 48.5f, 3.5f, 7.5f, 1.3f, 24.4f, "PlasticBlack", 0.0003f, true);
                C("RearWallA", -49f, 49.2f, -5f, 17f, 26.8f, 28.8f, "PlasticBlack", 0.0004f); C("RearWallB", -49f, 49.2f, -5f, 17f, 21.2f, 23.1f, "PlasticBlack", 0.0004f); C("Trough", -47.5f, 47.5f, 6f, 7f, 23.1f, 26.8f, "Void", 0f);
                // боковины: сзади высокие (17 мм), в 13 мм от петли опускаются косым краем к лотку (v5_carriage_jam_banknote)
                foreach (float swx in new[] { -48.1f, 48.3f })
                    MeshObj(ct2, "SideWall", AdmMeshKit.Plate("car_side139", new[] { new Vector2(0.0288f, 0.0170f), new Vector2(0.0132f, 0.0170f), new Vector2(0.0122f, 0.0140f), new Vector2(0.0045f, 0.0092f), new Vector2(0.0020f, 0.0088f), new Vector2(0.0020f, -0.0050f), new Vector2(0.0288f, -0.0050f) }, 0.0018f, 'x'), new Vector3(swx * 0.001f, 0, 0), Quaternion.identity, "PlasticBlack", false);
                foreach (var (oa, ob) in new[] { (-33f, -22.7f), (-20.1f, 16.6f), (19.3f, 41.8f) }) C("TrayWindow", oa, ob, 7.5f, 7.9f, 16.8f, 20.9f, "SteelHammer", 0f);   // сквозь окна виден молотковый настил головы
                foreach (float rx in new[] { -21.9f, 18f }) C("TrayRib", rx - 0.5f, rx + 0.5f, 7.5f, 12.5f, 1.4f, 21.2f, "PlasticBlack", 0.0002f);
                foreach (float mx3 in new[] { -35.2f, 32.2f }) Cyl(ct2, "TrayMark", new Vector3(mx3, 7.55f, 11.5f) * 0.001f, new Vector3(0.0040f, 0.0003f, 0.0040f), "PlasticGloss");
                foreach (float kx2 in new[] { -37.7f, -1.3f, 35f }) { C("ClipSocket", kx2 - 3.6f, kx2 + 3.6f, 7.5f, 7.9f, 3.1f, 8.4f, "PcbBlack", 0f); C("Clip", kx2 - 1.9f, kx2 + 1.9f, 7.6f, 9f, 5.2f, 7.4f, "PlasticBlack", 0.0002f); }
                foreach (float vx in new[] { -25.7f, 22.2f }) Cyl(ct2, "TrayScrew", new Vector3(vx, 8.2f, 10f) * 0.001f, new Vector3(0.0053f, 0.0014f, 0.0053f), "Zinc");
                C("HingeGap", -43f, 41f, 7.5f, 7.9f, -3.6f, -0.2f, "PcbBlack", 0f);
                // проушины петли вперемежку: шесть высоких и между ними пять низких
                foreach (float hx3 in new[] { -38f, -23.4f, -8.6f, 6.5f, 21.5f, 36.6f }) C("HingeKnuckle", hx3 - 3.4f, hx3 + 3.4f, 6f, 10.6f, -5.4f, 1.4f, "PlasticBlack", 0.0006f);
                foreach (float hx3 in new[] { -30.7f, -16.1f, -1.1f, 14f, 28.8f }) C("HingeKnuckleLow", hx3 - 3.9f, hx3 + 3.9f, 6f, 8.6f, -6.4f, -0.6f, "PlasticBlack", 0.0004f);
                C("HingeStep", -38f, 36.6f, 7.4f, 8.1f, -8.6f, -6.6f, "PlasticBlack", 0.0002f);
                C("GearBlock", -59.5f, -49f, -4f, 10f, -3.1f, 3.6f, "PlasticBlack", 0.0006f);
            }
            BuildCarriageLower(ped.transform, car.transform);

            // датчик положения валидатора — по видео 22.12 покадрово (8–13,5 с: при задвинутой зоне скрыт под рамкой на заднем
            // торце валидатора, при выдвижении открывается) и фото сверху: белый концевик на чёрной молотковой площадке СРАЗУ за
            // рамкой каретки пьедестала — толкатель вперёд, его конец ≈2 см от рамки; красные наконечники справа (к правому борту);
            // корпус ≈на оси пьедестала (+5 мм); на площадке слева круглое отверстие и винты, позади — два белых капроновых штыря.
            // Защёлки рядом нет (на эталоне снята — уточнение заказчика 23.12).
            var vp = Node("sens_validator_pos", _root, new Vector3(0.0795f, y0 + 0.0476f, -0.0055f));
            {
                // мм: x — от середины площадки, z — от её переднего края назад; y — в координатах узла (верх площадки −12 мм)
                Vector3 M(float mx, float y, float mz) => new Vector3(mx * 0.00113f, y, -0.0085f + mz * 0.00132f);   // площадка 122×61 мм: мерили, когда она считалась на 10 мм выше, — вышло мелко
                Vector2 Q(float mx, float mz) => new Vector2(mx * 0.00113f, -0.0085f + mz * 0.00132f);
                Vector3 S(float sx, float y, float sz) => new Vector3(sx * 0.00113f, y, sz * 0.00132f);
                var vt = vp.transform; const float yb0 = -0.0120f;
                MeshObj(vt, "Bridge", AdmMeshKit.Plate("vps_bridge151", new[] { Q(-54f, 0f), Q(54f, 0f), Q(52.8f, 27.5f), Q(47.4f, 36.2f), Q(47f, 45.2f), Q(46f, 46f), Q(-46f, 46f), Q(-47f, 45.2f), Q(-46.6f, 36.2f), Q(-53.6f, 27.5f) }, 0.0020f, 'y'), new Vector3(0, yb0 - 0.0010f, 0), Quaternion.identity, "SteelHammer", false);
                foreach (var (sa, sb) in new[] { (-45.5f, -24.6f), (22.3f, 45f) }) Box(vt, "BridgeSlot", M((sa + sb) / 2f, yb0 + 0.0001f, 36.6f), S(sb - sa, 0.0003f, 1.4f), "Void", false, 0f);
                foreach (var (sa, sb) in new[] { (-45.5f, -24.6f), (22.3f, 45f) }) Box(vt, "BridgeSlotEdge", M((sa + sb) / 2f, yb0 + 0.0003f, 37.6f), S(sb - sa, 0.0004f, 0.7f), "EdgeGlint", false, 0f);
                foreach (var (hx2, hz2, hd) in new[] { (-45.5f, 16f, 11f), (46.2f, 15.4f, 11f), (26f, 3.9f, 4f), (48.4f, 3.9f, 4f) }) Cyl(vt, "BridgeHole", M(hx2, yb0 + 0.0001f, hz2), new Vector3(hd * 0.001f, 0.0003f, hd * 0.001f), "Void");
                foreach (float rx in new[] { -48.4f, -27.3f }) { Cyl(vt, "BridgeRivet", M(rx, yb0 + 0.0005f, 4.7f), new Vector3(0.0056f, 0.0011f, 0.0056f), "Zinc"); Cyl(vt, "BridgeRivetPit", M(rx, yb0 + 0.0011f, 4.7f), new Vector3(0.0027f, 0.0003f, 0.0027f), "Void"); }
                foreach (float sg in new[] { -1f, 1f })
                {
                    Box(vt, "BridgeLeg", M(sg * 53.2f, (yb0 - 0.0470f) / 2f, 14f), S(1.5f, 0.0350f, 26f), "SteelHammer", false, 0f);
                    Box(vt, "BridgeFoot", M(sg * 45.2f, -0.0466f, -3f), S(17.5f, 0.0016f, 24f), "SteelHammer", false, 0.0006f);
                    Cyl(vt, "FootWasher", M(sg * 46.3f, -0.0454f, -9.7f), new Vector3(0.0090f, 0.0010f, 0.0090f), "Zinc"); Cyl(vt, "FootNut", M(sg * 46.3f, -0.0432f, -9.7f), new Vector3(0.0072f, 0.0034f, 0.0072f), "Zinc"); Cyl(vt, "FootStud", M(sg * 46.3f, -0.0392f, -9.7f), new Vector3(0.0044f, 0.0060f, 0.0044f), "Zinc");
                }
                MeshObj(vt, "AdjustPlate", AdmMeshKit.Plate("vps_adjust151", new[] { Q(-23f, 1.8f), Q(23.5f, 1.8f), Q(22f, 36.8f), Q(16f, 42.3f), Q(-16.5f, 42.3f), Q(-22.5f, 37f) }, 0.0015f, 'y'), new Vector3(0, yb0 + 0.0008f, 0), Quaternion.identity, "SteelHammer", false);
                foreach (float ax2 in new[] { -14.7f, 12.8f })
                {   // продольные пазы 3,7×20 мм: в них ходят винты щеки, в верхнем конце видно отверстие площадки (v5_validator_pos_sensor_chains, по плоскости площадки)
                    Box(vt, "AdjustSlot", M(ax2, yb0 + 0.0016f, 29.7f), new Vector3(0.0037f, 0.0003f, 0.0166f), "ShelfBlack", false, 0f);
                    foreach (float az2 in new[] { 23.4f, 36.0f }) Cyl(vt, "AdjustSlotEnd", M(ax2, yb0 + 0.0016f, az2), new Vector3(0.0037f, 0.0003f, 0.0037f), "ShelfBlack");
                    Cyl(vt, "AdjustHole", M(ax2, yb0 + 0.0017f, 35.6f), new Vector3(0.0034f, 0.0003f, 0.0034f), "Void");
                }
                foreach (var (bx2, bz2) in new[] { (-14.7f, 27.3f), (12.8f, 28.4f) }) { Cyl(vt, "AdjustWasher", M(bx2, yb0 + 0.0019f, bz2), new Vector3(0.0070f, 0.0007f, 0.0070f), "Zinc"); Cyl(vt, "AdjustBolt", M(bx2, yb0 + 0.0034f, bz2), new Vector3(0.0054f, 0.0026f, 0.0054f), "Zinc"); Cyl(vt, "AdjustHex", M(bx2, yb0 + 0.0048f, bz2), new Vector3(0.0026f, 0.0003f, 0.0026f), "Void"); }
                Box(vt, "AdjustFlange", M(1.2f, yb0 + 0.0088f, 2.9f), S(47.5f, 0.0176f, 1.3f), "SteelHammer", false, 0.0004f);
                // KDN-1: белая планка спереди, воротник и толкатель, корпус позади щеки — слева скошен, угол скруглён
                Box(vt, "KDN", M(0.7f, yb0 + 0.0084f, 1.1f), S(40.3f, 0.0150f, 2.2f), "White", true, 0.0006f);
                MeshObj(vt, "KDNBody", AdmMeshKit.Plate("kdn_body151", new[] { Q(-15.4f, 3.5f), Q(16.8f, 3.5f), Q(16.2f, 21f), Q(-7.6f, 21f), Q(-9.6f, 20.5f), Q(-11.4f, 19f), Q(-12.6f, 16.6f) }, 0.0130f, 'y'), new Vector3(0, yb0 + 0.0088f, 0), Quaternion.identity, "White", true);
                Cyl(vt, "PlungerCollar", new Vector3(-0.0066f, yb0 + 0.0096f, -0.0092f), new Vector3(0.0092f, 0.0036f, 0.0092f), "White", Quaternion.Euler(90, 0, 0));
                Cyl(vt, "Plunger", new Vector3(-0.0066f, yb0 + 0.0096f, -0.0170f), new Vector3(0.0064f, 0.0130f, 0.0064f), "White", Quaternion.Euler(90, 0, 0));
                MeshObj(vt, "PlungerTip", AdmMeshKit.Lathe("vps_tip128", new[] { new Vector2(0.0032f, 0f), new Vector2(0.0030f, -0.0010f), new Vector2(0.0022f, -0.0019f), new Vector2(0.0010f, -0.0024f), new Vector2(0.00001f, -0.0025f) }, 20), new Vector3(-0.0066f, yb0 + 0.0096f, -0.0235f), Quaternion.identity, "White", false);
                for (int k = 0; k < 2; k++)
                {
                    float lz = 18.6f - k * 5.7f; var along = Quaternion.Euler(0, 0, 90);
                    Cyl(vt, "Lug", M(22.8f, yb0 + 0.0088f, lz), new Vector3(0.0056f, 0.0124f, 0.0056f), "LugRed", along); Cyl(vt, "LugNeck", M(34.4f, yb0 + 0.0088f, lz), new Vector3(0.0045f, 0.0116f, 0.0045f), "LugRed", along);
                    MeshObj(vt, "LugWire", AdmMeshKit.Tube("vps_wire151_" + k, new[] { M(39f, yb0 + 0.0088f, lz), M(45.5f, yb0 + 0.0095f, lz + 2.5f), M(50.5f - k, yb0 + 0.0100f, 27f), M(50f - k, yb0 + 0.0060f, 40f), M(44f - k, yb0 - 0.0080f, 52f) }, 0.0009f, 6, 6), Vector3.zero, Quaternion.identity, k == 0 ? "White" : "PlasticBlack", false);
                }
                // белые стяжки: хвост в отверстии планки, головка над ней
                foreach (float tx2 in new[] { -19.8f, 18.5f })
                {
                    Box(vt, "TieTail", M(tx2, yb0 + 0.0022f, 41.4f), S(3.4f, 0.0016f, 6.4f), "Capron", false, 0.0004f);
                    Box(vt, "TieHead", M(tx2, yb0 + 0.0050f, 47.2f), S(5.6f, 0.0060f, 6.4f), "Capron", false, 0.0008f).transform.localRotation = Quaternion.Euler(18f, 0, 0);

                }
            }
            Sensor(vp, 10, "validator_drawer", SensorWatch.Closed, "XP4.3-4");

            // кабель-цепи от выдвижных зон к корпусу — по фото и видео головы без крышки (22.12), размеры сняты по кадрам
            // с привязкой к габаритам головы и неподвижным ветвям. Обе лежат плашмя широкой «U», петля при задвинутых зонах —
            // у задней стенки. Сервисная: подвижная ветвь вдоль левого борта (−204 мм), концевик сбоку от БП; неподвижная — у
            // центра (−44 мм). Валидатора: неподвижная — рядом с ней (−20 мм), подвижная — справа от каретки валидатора
            // (+143 мм). Неподвижные концевики — бок о бок на ≈2/3 глубины, загнуты вниз; жгуты уходят вниз у перегородки.
            float cy = y0 + 0.08175f;   // верх цепей ≈119 мм — проходят под передней поперечиной (фото 22.12)
            BuildChain("CableChain_Service", sd.transform, -0.0470f, -0.2058f, -0.0690f, 0.0535f, 0f, cy, -0.030f, -0.112f, false);
            BuildChain("CableChain_Validator", vd.transform, -0.0204f, 0.1545f, -0.0690f, 0.0357f, 0.0790f, cy, -0.024f, -0.112f, true);
            {   // последние 5 см хода петля стягивается, подвижная ветвь ложится наклонно (видео 12,5–14,5 с, фото 1)
                var ecv = _root.Find("CableChain_Validator").GetComponent<EnergyChain>(); ecv.tightFrom = -0.2000f; ecv.keyZ = new[] { -0.2882f, -0.3115f };
                ecv.keyP = Mm(-20.4f, -69f, -22.4f, -31.3f, -24f, 6f, 2f, 31.5f, 37.9f, 39.5f, 69.7f, 21.6f, 99.3f, 1.2f, 116.5f, -31.6f, 127.8f, -66.5f, 135f, -103.2f, 139.8f, -139.9f, 144.8f, -176.3f, 149f, -212.9f, 153f, -250.7f, 154.5f, -288.2f,   // фото 1: лапка
                    -20.4f, -69f, -22.8f, -30.8f, -24.7f, 6.8f, 2.6f, 28.4f, 38f, 31.4f, 64.1f, 5.9f, 89.6f, -19.7f, 100.6f, -58f, 111.6f, -93.9f, 121.7f, -129f, 130.1f, -165.3f, 138.2f, -201.1f, 145.6f, -237.1f, 151.2f, -274f, 154.5f, -311.5f);   // видео 14,5 с: полный ход
                ecv.homeP = Mm(-20.4f, -69f, -20.8f, -31.6f, -21.4f, 5.7f, -21f, 43f, -15.8f, 79.9f, -10.8f, 116.8f, -4.6f, 153.4f, 17.0f, 183.6f, 52.0f, 196.6f, 87.6f, 198.6f, 108.4f, 170.4f, 128.6f, 139.8f, 143f, 106f, 153.4f, 70.9f, 154.5f, 35.7f); ecv.homeZ = 0.0357f; ecv.homeTo = -0.0500f;
                ecv.Refresh();
                var ecs = _root.Find("CableChain_Service").GetComponent<EnergyChain>(); ecs.tightFrom = -0.2500f; ecs.keyZ = new[] { -0.3930f };
                ecs.keyP = Mm(-47f, -69f, -48.7f, -32.1f, -73.3f, -6f, -109f, -10.5f, -136.2f, -36.7f, -160f, -64.5f, -173.7f, -98.5f, -187f, -133.6f, -199.1f, -169.2f, -202.4f, -205.7f, -204.7f, -242.6f, -206f, -281f, -206.4f, -318.5f, -206.2f, -356f, -205.8f, -393f);   // видео 6,5 и 14,5 с
                ecs.homeP = Mm(-47f, -69f, -46.3f, -32f, -46.4f, 5.1f, -46.4f, 42.5f, -46.8f, 79.8f, -48.9f, 116.7f, -56.6f, 152.9f, -80.1f, 181.4f, -107.5f, 206f, -144f, 209f, -176.1f, 195.4f, -196.3f, 164.3f, -203.8f, 127.4f, -206.7f, 91f, -205.8f, 53.5f); ecs.homeZ = 0.0535f; ecs.homeTo = -0.0400f;
                ecs.Refresh();
            }
            foreach (Transform c in edge) if (c.name == "HeadGapDark" || c.name.StartsWith("HeadSideTabFront")) { var gc = c.gameObject.AddComponent<GapCover>(); gc.whenOut = c.name.StartsWith("HeadSideTabFront"); gc.drawer = c.localPosition.x < 0 ? sd.transform : vd.transform; gc.home = gc.drawer.localPosition.z; }
            BuildHeadRearDetails(y0);
            BuildHeadFrameAndRails(y0, sd.transform, vd.transform);
            ShrinkInterior(sd.transform, vd.transform, vlid);
        }

        static readonly HashSet<Transform> SafeParts = new HashSet<Transform>();

        /// <summary>Стальная голова и начинка сняты с фото в масштабе «корпус 500 мм, глубина 615 мм»; настоящие — 485 и 587 мм (паспорт и фото v5).
        /// Всё, кроме пластиковых панелей с тем, что на них, крышки и внешних кабелей, уходит в группу с масштабом (x от оси, z от тыла панелей).</summary>
        static void ShrinkInterior(Transform sd, Transform vd, Transform vlid)
        {
            var handle = vlid.Find("Handle"); handle.SetParent(vd, true);   // рукоятка — часть лица, её размер настоящий
            var skip = new HashSet<string> { "top_cover", "Cables", "HeadPanelEdge", "SideOrangeSticker" };
            var kids = new List<Transform>(); foreach (Transform c in _root) kids.Add(c);
            var inner = Group(_root, "HeadInner");
            foreach (var c in kids) if (!SafeParts.Contains(c) && c != sd && c != vd && !skip.Contains(c.name)) c.SetParent(inner, false);
            inner.localPosition = new Vector3(0, 0, InCz); inner.localScale = new Vector3(InKx, 1f, InKz);
            var face = new HashSet<string> { "FrontPanelLeft", "CashierSticker", "ReceiptPrinter", "KeyCylinder", "KeyFace", "KeyNumber", "SideBarcode", "FrontPanelRight", "InsertArrow", "Keypad", "display_module", "BanknoteEntry", "Handle", "PocketShade" };
            foreach (var d in new[] { sd, vd })
            {
                kids.Clear(); foreach (Transform c in d) kids.Add(c);
                var g = Group(d, "DrawerInner");
                foreach (var c in kids)
                    if (!face.Contains(c.name) && !c.name.StartsWith("Key_")) c.SetParent(g, false);
                    else c.localPosition += Vector3.back * 0.0066f;   // тыл панелей на 2,8 мм ближе к двери, вровень с передней кромкой поперечины (видео 2 и 6,5 с, фото 2); сама панель глубже на 3,8 мм (низ скоса на видео 2 и 4,5 с и фото 2): лицо ещё ближе к двери
                g.localPosition = new Vector3((InKx - 1f) * d.localPosition.x, 0, InCz); g.localScale = new Vector3(InKx, 1f, InKz);
            }
            handle.SetParent(vlid, true);
            foreach (var ec in _root.GetComponentsInChildren<EnergyChain>(true)) { ec.drawerScale = 1f / InKz; ec.Refresh(); }
            foreach (var fc in _root.GetComponentsInChildren<FlexConduit>(true)) fc.Rebuild();
        }

        /// <summary>
        /// Рама головы и направляющие (фото сверху без крышки 22.12): передняя поперечина над ящиками (с отверстиями и винтами,
        /// под ней проходят ИБП и кабель-цепи), отбортовка по верху левого, правого и заднего бортов (на ней лежит крышка);
        /// у сервисной зоны — телескопические хромированные направляющие-трубки слева и справа (наружная — на голове, внутренняя —
        /// на зоне) и правая стенка зоны с двумя круглыми отверстиями. В коробе УЗО — провода к автомату с красными наконечниками.
        /// </summary>
        static void BuildHeadFrameAndRails(float y0, Transform sd, Transform vd)
        {
            float hw = HeadW / 2f, F = HeadFront, yTop = y0 + HeadH;
            var g = Group(_root, "HeadFrame");
            // передняя поперечина: 15 мм вглубь, 7,5 мм высотой, под крышкой
            // задняя кромка −272,5 (видео 2 с), передняя −294 (фото 1 при выдвинутых зонах); bz — линия винтов
            float bz = -0.2805f, byc = yTop - 0.008f - 0.00375f;
            const float bzR = -0.2730f, bzF = -0.2925f, bzC = (bzR + bzF) / 2f, bzW = bzR - bzF;
            // фото сверху 22.12 и видео (0 с): над крышкой валидатора задняя кромка поперечины вырезана двумя полукруглыми
            // выемками (≈32 мм шириной, ≈11 мм вглубь, между ними зуб ≈8 мм) — под два передних выступа крышки валидатора
            const float nL = 0.0328f, nR = 0.1240f, tL = 0.0706f, tR = 0.0845f;   // выемки 33…70,5 и 84,5…124 мм, глубина ≈12 мм (видео 2 с)
            float bxl = -hw + 0.002f, bxr = hw - 0.002f;
            {   // кромка обведена по фото 1 крупно: ровный край, две волны глубиной 14 мм, масштаб — по заклёпке и винту на самой поперечине, между ними плоский зубец. Поперечина — лист 2 мм, спереди отогнут
                // вниз на 7,5 мм: рамка валидатора с винтами проходит под ней с зазором, поэтому в волнах виден её язычок и лежит тень
                Vector2[] wave = { new Vector2(26.2f, 0.0f), new Vector2(29.7f, 0.7f), new Vector2(32.5f, 3.8f), new Vector2(35.4f, 8.0f), new Vector2(39.6f, 12.2f), new Vector2(45.3f, 13.5f), new Vector2(52.3f, 13.6f), new Vector2(58.7f, 11.9f), new Vector2(62.9f, 9.0f), new Vector2(66.5f, 5.4f), new Vector2(69.3f, 1.5f), new Vector2(72.1f, 0.0f), new Vector2(77.4f, 0.0f), new Vector2(82.7f, 0.3f), new Vector2(86.2f, 3.0f), new Vector2(89.8f, 7.2f), new Vector2(94.0f, 11.3f), new Vector2(99.7f, 13.4f), new Vector2(106.0f, 13.6f), new Vector2(111.7f, 12.5f), new Vector2(116.6f, 9.6f), new Vector2(120.2f, 5.3f), new Vector2(123.0f, 1.4f), new Vector2(125.5f, 0.0f) };   // x от оси головы и глубина, мм
                var bar = new List<Vector2> { new Vector2(bxl, bzF), new Vector2(bxr, bzF), new Vector2(bxr, bzR) };
                for (int k = wave.Length - 2; k >= 0; k--)
                {   // сглаживание Катмулла — Рома, 5 шагов на участок
                    Vector2 q0 = wave[Mathf.Min(k + 2, wave.Length - 1)], q1 = wave[k + 1], q2 = wave[k], q3 = wave[Mathf.Max(k - 1, 0)];
                    for (int u5 = 0; u5 < 5; u5++)
                    {
                        float u = u5 / 5f, u2 = u * u, u3 = u2 * u;
                        var q = 0.5f * (2f * q1 + (q2 - q0) * u + (2f * q0 - 5f * q1 + 4f * q2 - q3) * u2 + (3f * q1 - q0 - 3f * q2 + q3) * u3);
                        bar.Add(new Vector2(q.x * 0.001f, bzR - Mathf.Max(0f, q.y) * 0.001f));
                    }
                }
                bar.Add(new Vector2(wave[0].x * 0.001f, bzR)); bar.Add(new Vector2(bxl, bzR));
                MeshObj(g, "FrontBar", AdmMeshKit.Plate("front_bar159", bar.ToArray(), 0.0020f, 'y'), new Vector3(0, byc + 0.00275f, 0), Quaternion.identity, "BarHammer", true);
                foreach (var (fa, fb2) in new[] { (bxl, -0.0475f), (-0.0411f, bxr) }) Box(g, "FrontBarFlange", new Vector3((fa + fb2) / 2f, byc, bzF + 0.0010f), new Vector3(fb2 - fa, 0.0075f, 0.0020f), "HeadTop", false, 0.0003f);   // вырез 6,4 мм у средней гайки (фото 2 крупно)
                Box(g, "BarGlint", new Vector3((bxl + bxr) / 2f, byc + 0.00385f, bzF + 0.0007f), new Vector3(bxr - bxl - 0.004f, 0.0003f, 0.0009f), "EdgeGlint", false, 0f);   // блик на сгибе по переднему краю (все ракурсы)
            }
            // на поперечине (фото 1 сверху и видео 22.12, 2 с) — только одна группа левее середины: заклёпочное кольцо Ø≈7 мм,
            // шестигранная гайка ближе к переднему краю и винт с крестом; остальная поперечина гладкая (ряда отверстий нет)
            Cyl(g, "BarRivet", new Vector3(-0.0339f, byc + 0.0041f, bz), new Vector3(0.0075f, 0.0008f, 0.0075f), "Zinc");
            Cyl(g, "BarRivetHole", new Vector3(-0.0339f, byc + 0.0046f, bz), new Vector3(0.0040f, 0.0004f, 0.0040f), "BoltDull");
            Cyl(g, "BarHole", new Vector3(-0.0198f, byc + 0.0039f, bz - 0.0042f), new Vector3(0.0052f, 0.0004f, 0.0052f), "Void");   // фото 1 и 2 крупно: тёмное отверстие
            Cyl(g, "BarScrew", new Vector3(-0.0038f, byc + 0.0042f, bz), new Vector3(0.0072f, 0.001f, 0.0072f), "Zinc");
            Box(g, "BarScrewSlotA", new Vector3(-0.0038f, byc + 0.0048f, bz), new Vector3(0.0045f, 0.0004f, 0.0008f), "PcbBlack", false, 0f);
            Box(g, "BarScrewSlotB", new Vector3(-0.0038f, byc + 0.0048f, bz), new Vector3(0.0008f, 0.0004f, 0.0045f), "PcbBlack", false, 0f);
            // отбортовка по верху бортов (внутрь 12 мм)
            float zf0 = -0.2734f, zb1 = SafeBack - 0.01f;
            // левая отбортовка — один лист: полная ширина 25,5 мм, на двух участках (−233…−205 и −140,6…−84) срезана до полки 10,8 мм (фото 1 и 2, видео 4,5; 6,5 и 14,5 с — сошлись до 1 мм)
            {
                const float w1 = -0.2252f, w2 = -0.2379f, w3 = -0.2416f; float x0f = -hw + 0.0003f;
                MeshObj(g, "FlangeL", AdmMeshKit.Plate("flange_l164", new[] { new Vector2(x0f, zf0), new Vector2(w1, zf0), new Vector2(w1, -0.2314f), new Vector2(w3, -0.2314f), new Vector2(w3, -0.2034f), new Vector2(w1, -0.2034f), new Vector2(w1, -0.1406f),
                    new Vector2(w2, -0.1406f), new Vector2(w2, -0.0833f), new Vector2(w1, -0.0833f), new Vector2(w1, 0.1988f), new Vector2(x0f, 0.1988f) }, 0.0020f, 'y'), new Vector3(0, byc + 0.00275f, 0), Quaternion.identity, "HeadTop", false);
            }
            // планки с заклёпочными гайками под винты крышки: левый угол и середина, гайки на 98 мм от дна, прямо за передней стенкой поперечины (фото 2 крупно)
            foreach (var (gx, ga, gb2) in new[] { (-0.2415f, -0.2480f, -0.2340f), (-0.0443f, -0.0515f, -0.0371f) })
            {
                Box(g, "NutTab", new Vector3((ga + gb2) / 2f, y0 + 0.1005f, -0.2896f), new Vector3(gb2 - ga, 0.0200f, 0.0014f), "HeadTop", false, 0f);
                Cyl(g, "NutTabRivnut", new Vector3(gx, y0 + 0.0980f, -0.2906f), new Vector3(0.0072f, 0.0010f, 0.0072f), "Zinc", Quaternion.Euler(90, 0, 0)); Cyl(g, "NutTabHole", new Vector3(gx, y0 + 0.0980f, -0.2912f), new Vector3(0.0036f, 0.0003f, 0.0036f), "Void", Quaternion.Euler(90, 0, 0));
            }
            Box(g, "SideSeam", new Vector3(-0.0920f, y0 + 0.0011f, SafeBack - 0.0065f), new Vector3(0.1020f, 0.0008f, 0.0012f), "Zinc", false, 0f);   // светлая щель на стыке задней стенки с дном
            foreach (float bz2 in new[] { -0.2102f, -0.2266f }) Cyl(g, "SideScrew", new Vector3(-0.2435f, y0 + 0.0370f, bz2), new Vector3(0.0068f, 0.0060f, 0.0068f), "Zinc", Quaternion.Euler(0, 0, 90));
            Box(g, "FlangeR", new Vector3(hw - 0.0110f, byc + 0.00275f, (zf0 + NicheZ0) / 2f), new Vector3(0.0220f, 0.0020f, NicheZ0 - zf0), "HeadTop", false, 0f);   // 23,5 мм (четыре ракурса), было 17
            // задняя отбортовка с полукруглым вырезом под кабель посередине (≈32 мм, чуть левее оси — фото 22.12 и кадры видео)
            {   // R 17,7 мм, край отбортовки на 196,5 (видео 2 с и фото 1)
                // край полки на 198,8 (три ракурса), вырез R15,5 с галтелями R3,5 по краям, наружные углы скруглены
                const float nxc = -0.0159f, nr = 0.0155f, nzc = 0.1995f, fr = 0.0035f, fz0 = 0.1988f, fz1 = 0.2247f; float fl0 = -hw + 0.0003f, fl1 = 0.1845f, fr1 = hw - 0.0003f, rl = 0.0030f, rr2 = 0.0055f;
                var fb = new List<Vector2>(); float fdz = fz0 + fr - nzc, fdx = Mathf.Sqrt((nr + fr) * (nr + fr) - fdz * fdz), fa0 = Mathf.Atan2(-fdz, fdx) * Mathf.Rad2Deg;
                void Arc(float cx0, float cz0, float r0, float d0, float d1, int n) { for (int k = 0; k <= n; k++) { float a = Mathf.Lerp(d0, d1, k / (float)n) * Mathf.Deg2Rad; fb.Add(new Vector2(cx0 + r0 * Mathf.Cos(a), cz0 + r0 * Mathf.Sin(a))); } }
                fb.Add(new Vector2(fl0, fz0));
                Arc(nxc - fdx, fz0 + fr, fr, -90f, fa0, 5); Arc(nxc, nzc, nr, 180f + fa0, -fa0, 20); Arc(nxc + fdx, fz0 + fr, fr, 180f - fa0, 270f, 5);
                fb.Add(new Vector2(fl1, fz0)); fb.Add(new Vector2(fl1, 0.2060f)); fb.Add(new Vector2(fr1, 0.2060f));
                Arc(fr1 - rr2, fz1 - rr2, rr2, 0f, 90f, 6); Arc(fl0 + rl, fz1 - rl, rl, 90f, 180f, 5);
                MeshObj(g, "FlangeBack", AdmMeshKit.Plate("flange_back159", fb.ToArray(), 0.0020f, 'y'), new Vector3(0, byc + 0.00275f, 0), Quaternion.identity, "HeadTop", false);
                foreach (var (ga2, gb2) in new[] { (fl0 + 0.0255f, nxc - fdx - 0.0010f), (nxc + fdx + 0.0010f, fl1 - 0.0010f) })   // светлая кромка задней полки (видно на всех кадрах)
                    Box(g, "LipGlint", new Vector3((ga2 + gb2) / 2f, byc + 0.0036f, fz0 + 0.0002f), new Vector3(gb2 - ga2, 0.0009f, 0.0006f), "EdgeGlint", false, 0f);
            }
            // тусклые болты в дне сервисной зоны (фото 1 крупно) — такие же, как в зоне валидатора
            foreach (float fbx in new[] { -0.2008f, -0.0566f }) { Cyl(g, "FloorBolt", new Vector3(fbx, y0 + 0.0020f, 0.1058f), new Vector3(0.0078f, 0.0034f, 0.0082f), "BoltDull"); Cyl(g, "FloorBoltTop", new Vector3(fbx, y0 + 0.0039f, 0.1058f), new Vector3(0.0062f, 0.0006f, 0.0065f), "BoltDull"); }
            // Рельсы обеих зон — шариковые телескопические, стоят на ребре: наружная часть на голове, внутренняя на стенке зоны, средняя едет на
            // половину хода (v5_top_zones_full_out, фото сверху 21.12). Профиль — каталог ЗИП T-06949/T-06950 с рулеткой: наружная 42 мм, средняя
            // 33,5, внутренняя 21,5; у заднего торца наружной — два упора в 16 мм от края. Длина: валидатор 350 мм (каталог), сервисная зона — по
            // двум фото 21.12 444 мм с поправкой по рельсу валидатора → 450. u — от стенки зоны к борту.
            void Slide(string n, Transform drawer, float wall, float dir, float y, float faceMid, float lenMm, float innerFwd)
            {
                bool svcR = n == "RailL_" || n == "RailR_";
                float zc = (faceMid * 0.001f + HeadFront - InCz) / InKz, len = lenMm * 0.001f / InKz, z0 = zc - len / 2f, z1 = zc + len / 2f; float ox = drawer.localPosition.x;
                void Member(Transform p, string m, float px, float py, float w0, float w1, float l0, float l1, float hh, float th, float dl, float dz = 0f)
                {
                    Box(p, n + m + "Web", new Vector3(px + dir * (w0 + w1) / 2f, py, zc + dz), new Vector3(w1 - w0, hh * 2f, len - dl), "RailWeb", false, 0f);
                    if (m != "Outer") { TexMat("T_RailWallLight", false, 0.55f); Decal(p, n + m + "Wall", new Vector3(px + dir * (w1 + 0.0002f), py, zc + dz), new Vector2(len - dl - 0.001f, hh * 2f - 0.0022f), "T_RailWallLight", Quaternion.Euler(0f, dir > 0f ? -90f : 90f, 0f)); }   // снаружи стенка — светлый цинк
                    foreach (float sy in new[] { -1f, 1f })
                    {
                        Box(p, n + m + "Lip", new Vector3(px + dir * (l0 + l1) / 2f, py + sy * (hh - th / 2f), zc + dz), new Vector3(l1 - l0, th, len - dl), n == "RailL_" && m == "Inner" ? "RailWeb" : svcR && m == "Outer" && sy < 0f ? "RailWeb" : "RailChrome", false, 0.0004f);
                        // верх полки — полосы отражений хрома, снятые поперёк рельсов с фото 21.12 (светлое 180–230, между полосами 10–60); у левого сервисного выдвижная часть в тени
                        if (sy > 0f && !(n == "RailL_" && m == "Inner"))
                        {
                            string lt = m == "Inner" ? "T_RailLipB" : n == "ValRailL_" && m == "Mid" ? "T_RailLipD" : n == "RailL_" ? "T_RailLipC" : "T_RailLipA"; TexMat(lt, false, 0.55f);
                            Decal(p, n + m + "Shine", new Vector3(px + dir * (l0 + l1) / 2f, py + hh + 0.0002f, zc + dz), new Vector2(l1 - l0, len - dl), lt, Quaternion.Euler(90f, dir > 0f ? 0f : 180f, 0f));
                        }
                    }
                }
                Member(g, "Outer", wall, y, 0.0113f, 0.0125f, 0.0034f, 0.0125f, 0.0210f, 0.0011f, 0f);
                if (svcR)
                {
                    Box(g, n + "OuterStop", new Vector3(wall + dir * 0.0070f, y - 0.0019f, z1 - 0.0078f), new Vector3(0.0068f, 0.0270f, 0.0060f), "RailStop", false, 0.0010f);
                    Box(g, n + "OuterRim", new Vector3(wall + dir * 0.0036f, y - 0.0196f, zc - 0.006f), new Vector3(0.0008f, 0.0006f, len - 0.040f), "EdgeGlint", false, 0f);   // светлая кромка нижней полки
                }
                else foreach (float sy in new[] { -1f, 1f })
                    Box(g, n + "OuterStop", new Vector3(wall + dir * 0.0078f, y + sy * 0.0184f, z1 - 0.0166f), new Vector3(0.0062f, 0.0032f, 0.0080f), "Zinc", false, 0.0006f);
                // стенка наружной части со стороны зоны: блик посередине высоты (фото 1, левый рельс)
                TexMat("T_RailWall", false, 0.55f); Decal(g, n + "OuterWall", new Vector3(wall + dir * 0.0111f, y, zc), new Vector2(len - 0.002f, 0.0390f), "T_RailWall", Quaternion.Euler(0f, dir > 0f ? 90f : -90f, 0f));
                var mid = Group(g, n + "Middle");
                Member(mid, "Mid", wall, y, 0.0060f, 0.0070f, 0.0020f, 0.0103f, 0.01675f, 0.0011f, 0.034f);
                var sm = mid.gameObject.AddComponent<SlideMiddle>(); sm.drawer = drawer; sm.drawerScale = 1f / InKz;
                Member(drawer, "Inner", wall - ox, y - y0, n == "ValRailL_" ? -0.0022f : n == "RailR_" ? -0.0034f : 0f, 0.0012f, 0f, 0.0062f, 0.01075f, 0.0011f, 0f, -innerFwd * 0.001f / InKz);   // выдвижная часть стоит впереди неподвижной: конец на фото 2 на 10 мм (валидатор) и 5 мм (сервис) дальше
                // отгиб-упор на переднем конце внутренней части
                Box(drawer, n + "InnerStop", new Vector3(wall - ox + dir * 0.0038f, y - y0, z0 - 0.0006f - innerFwd * 0.001f / InKz), new Vector3(0.0076f, 0.0215f, 0.0012f), "RailChrome", false, 0.0003f);
            }
            float sdx = sd.localPosition.x;
            Slide("RailL_", sd, sdx - 0.0840f, -1f, y0 + 0.0214f, 333.3f, 450f, 5f);
            Slide("RailR_", sd, sdx + 0.0964f, 1f, y0 + 0.0214f, 333.3f, 450f, 5f);
            Slide("ValRailL_", vd, 0.0066f, -1f, y0 + 0.0214f, 282.6f, 350f, 10f);
            Slide("ValRailR_", vd, 0.1493f, 1f, y0 + 0.0214f, 282.6f, 350f, 10f);
            // опоры наружных частей: левый рельс — на борту, остальные — на стойках от дна
            foreach (float pz in new[] { -0.255f, -0.10f, 0.070f })
                Box(g, "ValRailPost", new Vector3(0.1493f + 0.0145f, y0 + 0.0205f, pz), new Vector3(0.0035f, 0.040f, 0.016f), "SteelHammer", false, 0.0005f);
            // перегородка между зонами продолжается вперёд за поперечину, под панели, и держит передние концы рельсов: чёрная стойка со
            // срезанным верхом, ступенька и серая планка с болтом (фото сверху 21.12 с двух точек — нос в ≈25 мм за лицом панелей)
            // нос — лист от дна, верх спускается вперёд: 84 мм у ступени (72 мм от лица панелей), 65 на 51 мм, 40 на 27 мм (обе точки съёмки, ошибка ≈1 мм)
            MeshObj(g, "DividerNose", AdmMeshKit.Plate("divider_nose146", new[] { new Vector2(-0.2750f, 0.0005f), new Vector2(-0.3520f, 0.0005f), new Vector2(-0.3680f, 0.0516f), new Vector2(-0.3740f, 0.0666f), new Vector2(-0.3726f, 0.0686f), new Vector2(-0.3473f, 0.0831f), new Vector2(-0.3238f, 0.0926f), new Vector2(-0.2750f, 0.0926f) }, 0.0050f, 'x'), new Vector3(-0.0160f, y0, 0), Quaternion.identity, "ShelfBlack", false);
            Box(g, "DividerNoseVent", new Vector3(-0.01345f, y0 + 0.0400f, -0.3480f), new Vector3(0.0003f, 0.0110f, 0.0160f), "Void", false, 0f);
            MeshObj(g, "DividerStep", AdmMeshKit.Plate("divider_step160", new[] { new Vector2(-0.2951f, 0.0800f), new Vector2(-0.3243f, 0.0800f), new Vector2(-0.3243f, 0.0952f), new Vector2(-0.2951f, 0.1058f) }, 0.0084f, 'x'), new Vector3(-0.0166f, y0, 0), Quaternion.identity, "ShelfBlack", false);
            // серая лапка-упор (фото 1 и 2, пояснение заказчика 23.12): ось — болт с гайкой в 89 мм от лица панелей и 72 мм от дна головы, лапка 11 мм
            // шириной со скруглённым задним концом R7,5, передний конец поднимают вверх. Длина снята с фото 2 (≈73 мм от оси)
            var pawl = Node("zone_pawl", g, new Vector3(-0.0272f, y0 + 0.0890f, -0.3063f));   // ширина 8,5 мм и место — фото 2 крупно
            {
                var pf = new List<Vector2>();
                for (int k = 0; k <= 10; k++) { float a = Mathf.Lerp(-90f, 90f, k / 10f) * Mathf.Deg2Rad; pf.Add(new Vector2(0.0078f * Mathf.Cos(a), 0.0075f * Mathf.Sin(a))); }
                pf.Add(new Vector2(-0.0755f, 0.0060f)); pf.Add(new Vector2(-0.0764f, 0.0050f)); pf.Add(new Vector2(-0.0764f, -0.0045f)); pf.Add(new Vector2(-0.0750f, -0.0055f));
                MeshObj(pawl.transform, "Pawl", AdmMeshKit.Prism("zone_pawl160", pf.ToArray(), 0.0085f, 0.0007f), Vector3.zero, Quaternion.identity, "PlateBlue", true);
                Box(pawl.transform, "PawlLug", new Vector3(-0.0026f, -0.0088f, -0.0605f), new Vector3(0.0034f, 0.0090f, 0.0090f), "PlateBlue", false, 0.0004f);   // язычок под лапкой слева (фото 1 и 2)
                var pc = pawl.GetComponent<AdmComponent>(); pc.motion = MotionKind.Hinge; pc.axis = Vector3.right; pc.amount = 28f;
                pawl.transform.localRotation = Quaternion.Euler(-35f, 0, 0);   // лежит вдоль скоса панели: передний конец в 52 мм от дна (фото 2 и видео 14,5 с). При −6° протыкала панель (замечание заказчика 23.12)
                vd.GetComponent<AdmComponent>().stopRelease = pc;
            }
            Cyl(g, "PawlNut", new Vector3(-0.0337f, y0 + 0.0890f, -0.3063f), new Vector3(0.0086f, 0.0040f, 0.0086f), "Zinc", Quaternion.Euler(0, 0, 90));
            Cyl(g, "PawlBolt", new Vector3(-0.0385f, y0 + 0.0890f, -0.3063f), new Vector3(0.0050f, 0.0080f, 0.0050f), "Zinc", Quaternion.Euler(0, 0, 90));
            // щека между цепями и левым рельсом валидатора: стоит на перегородке, спереди отгибается вправо над рельсом к поперечине
            // (фото 1: x −8,8 мм, изгиб в 150 мм от лица панелей; v5_validator_pos_sensor_chains: задний край скошен)
            MeshObj(g, "ChainGuard", AdmMeshKit.Plate("chain_guard146", new[] { new Vector2(-0.0010f, 0.1050f), new Vector2(-0.2421f, 0.1050f), new Vector2(-0.2421f, 0.0446f), new Vector2(-0.0180f, 0.0446f) }, 0.0015f, 'x'), new Vector3(-0.0068f, y0, 0), Quaternion.identity, "HeadInside", false);
            {   // верх щеки 105 мм от дна, стоит на полке перегородки (45 мм) — высота 60 мм
                var ga = new Vector3(-0.0068f, y0 + 0.0748f, -0.2421f); var gb = new Vector3(0.0056f, y0 + 0.0748f, -0.2575f);
                Box(g, "ChainGuardJog", (ga + gb) / 2f, new Vector3(0.0015f, 0.0604f, (gb - ga).magnitude + 0.001f), "HeadInside", false, 0f).transform.localRotation = Quaternion.LookRotation(gb - ga, Vector3.up);
                Box(g, "ChainGuardFront", new Vector3(0.0056f, y0 + 0.0748f, -0.2645f), new Vector3(0.0015f, 0.0604f, 0.0140f), "HeadInside", false, 0f);
            }
            // боковины лотка — на всю длину, до лицевой панели; верх отбортован внутрь
            foreach (float sgn in new[] { -1f, 1f })
            {
                // левый борт 53 мм от дна зоны, правый ниже — вровень с настилом (фото 2, видео 6,5 с)
                float wx = sgn < 0 ? -0.0847f : 0.0920f, wt = sgn < 0 ? 0.0530f : 0.0250f;
                Box(sd, sgn < 0 ? "SideWallL" : "SideWallR", new Vector3(wx, (0.0030f + wt) / 2f, (-0.3770f + 0.2070f) / 2f), new Vector3(sgn < 0 ? 0.0026f : 0.002f, wt - 0.0030f, 0.5840f), "HeadInside", true, 0.0005f);
                if (sgn < 0)
                {   // снаружи от цепи — высокий лист до 90 мм от дна зоны, передний край на −71,6 (четыре ракурса сошлись до пикселя); к нему притянута гофра; закрывает рельс сверху
                    MeshObj(sd, "ChainShelfWall", AdmMeshKit.Plate("chain_shelf157", new[] { new Vector2(-0.0716f, 0.0445f), new Vector2(-0.0716f, 0.0886f), new Vector2(-0.0706f, 0.0896f), new Vector2(0.1500f, 0.0896f), new Vector2(0.1500f, 0.0445f) }, 0.0015f, 'x'), new Vector3(-0.0935f, 0, 0), Quaternion.identity, "HeadInside", false);
                    Box(sd, "ChainShelfFoot", new Vector3(-0.0885f, 0.0452f, 0.0392f), new Vector3(0.0115f, 0.0015f, 0.2216f), "HeadInside", false, 0f);
                    Cyl(sd, "WallStud", new Vector3(-0.0772f, 0.0651f, -0.0926f), new Vector3(0.0033f, 0.0062f, 0.0033f), "Zinc", Quaternion.Euler(0, 0, 90));
                }
                if (sgn < 0)
                {
                    Box(sd, "SideWallTab", new Vector3(-0.0797f, wt - 0.0004f, (-0.3770f + 0.2070f) / 2f), new Vector3(0.0126f, 0.0016f, 0.5840f), "ShelfBlack", false, 0.0004f);
                    Box(sd, "SideWallEdge", new Vector3(-0.0856f, wt + 0.0002f, (-0.1090f + 0.2070f) / 2f), new Vector3(0.0018f, 0.0018f, 0.3160f), "HammerLit", false, 0f);   // светлая молотковая кромка борта кончается у скобы (фото 2, видео 2 и 6,5 с)
                    Cyl(sd, "SideWallPin", new Vector3(-0.0812f, wt + 0.0052f, -0.1045f), new Vector3(0.0026f, 0.0090f, 0.0026f), "Zinc");
                }
            }
            // провода в коробе УЗО: от автомата через стенку назад к вводу, жёлтый петлёй и синий, два красных наконечника у задней стенки
            void W(string n, Vector3[] pts, string mat, float r = 0.0016f) => MeshObj(g, n, AdmMeshKit.Tube("uzo156_" + n, pts, r, 8, 6), Vector3.zero, Quaternion.identity, mat, false);
            Vector3 U(float x, float h, float z) => new Vector3(x * 0.001f, y0 + h * 0.001f, z * 0.001f);
            // точки сняты с фото 1 и видео 2, 11 и 14,5 с: наконечники на выводах разъёма 220 В, на 40 мм от дна; жёлто-зелёный — петлёй вперёд и назад вправо, синий — вниз под
            // петлю и дугой в левую клемму; под полками и за наконечниками поперёк идёт белый кабель
            W("UzoWireYellow", new[] { U(212.0f, 38f, -181f), U(209.6f, 43f, -196f), U(207.0f, 47f, -209f), U(210.5f, 42f, -221.5f), U(222f, 28f, -229.5f), U(234f, 26f, -229.5f) }, "WireYellow");
            W("UzoWireYG", new[] { U(234f, 26f, -229.5f), U(243.5f, 34f, -221f), U(246.4f, 40f, -205f), U(246.2f, 42f, -186f), U(241.5f, 42f, -168f), U(233f, 40f, -158.5f), U(224f, 38f, -155.5f) }, "WireYGDark");
            W("UzoWireBlue", new[] { U(219.2f, 39f, -181f), U(216.5f, 36.5f, -190f), U(211.8f, 36f, -198.5f), U(208.5f, 42.0f, -205.5f), U(207.8f, 43.6f, -210.5f), U(210.8f, 39.0f, -220.0f), U(221.5f, 25.5f, -227.6f), U(233f, 23.6f, -228f) }, "Blue");   // от наконечника идёт под жёлтым и уходит вместе с ним
            W("UzoWireBlueUp", new[] { U(199.8f, 70f, -238.5f), U(200.2f, 82f, -235.5f), U(204.5f, 91.5f, -233.2f), U(212f, 96.0f, -234.5f), U(219.5f, 96.0f, -242f), U(222.7f, 92.5f, -250.5f), U(222.9f, 88f, -254.5f) }, "Blue");   // из чёрного кабеля дугой в левую клемму
            W("UzoBlueMark", new[] { U(213.8f, 35.0f, -195f), U(211.8f, 34f, -198.5f), U(210.0f, 31.5f, -203.5f) }, "WireYellow", 0.0025f);
            W("UzoBlueMark2", new[] { U(219.5f, 96.0f, -242f), U(221.6f, 94.6f, -246.5f), U(222.7f, 92.4f, -250.5f) }, "WireYellow", 0.0023f);
            W("UzoWireBrown", new[] { U(205.5f, 86f, -236f), U(217f, 92.5f, -235.5f), U(229.5f, 93.0f, -240.5f), U(236.5f, 93f, -245.5f), U(240.9f, 88f, -251.0f) }, "WireMaroon", 0.0011f);
            W("UzoCableBlack", new[] { U(199.5f, 5f, -262f), U(199f, 30f, -252f), U(199f, 58f, -243f), U(199.5f, 74f, -238f) }, "CableBlack", 0.0040f);
            W("UzoCableTag", new[] { U(199.3f, 20f, -256.0f), U(199f, 33f, -251.0f) }, "WireGrey", 0.0042f);   // белая бирка на чёрном кабеле (видео 14,5 с)
            W("UzoCableWhite", new[] { U(186.6f, 40f, -152f), U(192f, 27f, -156f), U(204f, 18f, -161.0f), U(216f, 21f, -163f), U(231f, 26f, -164.0f), U(244.5f, 30f, -165f) }, "White", 0.0030f);
            foreach (float lx in new[] { 0.2122f, 0.2193f })
            {
                Cyl(g, "UzoLug", new Vector3(lx, y0 + 0.0400f, -0.1660f), new Vector3(0.0066f, 0.0110f, 0.0066f), "LugRed", Quaternion.Euler(90, 0, 0));
                Cyl(g, "UzoLugNeck", new Vector3(lx, y0 + 0.0393f, -0.1770f), new Vector3(0.0054f, 0.0115f, 0.0054f), "LugRed", Quaternion.Euler(90, 0, 0));
            }
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) if (c.gameObject.name != "FrontBar") UnityEngine.Object.DestroyImmediate(c);
        }

        /// <summary>
        /// Задняя часть головы за зоной валидатора — по фото сверху без крышки (22.12, крупно): на задней стенке чёрный блок
        /// с перфорированной лицевой стороной и круглой головкой по центру (на пластине с винтом); к нему слева два белых кабеля
        /// (уходят вниз у перегородки), справа чёрный и белый — вдоль стенки к пластине паза подключения; толстый белый — вниз
        /// и вперёд вдоль правого края к коробу УЗО; чёрный — к концевику KDN. Перед стенкой на дне: шпилька заземления с гайкой,
        /// жёлтый и жёлто-зелёный провода на красных наконечниках, жёлтый знак заземления; белое крестовое крепление стяжки,
        /// цветной шлейф с чёрной колодкой уходит в круглое отверстие дна.
        /// </summary>
        static void BuildHeadRearDetails(float y0)
        {
            var g = Group(_root, "HeadRearDetails");
            float zR = SafeBack - 0.01f, yF = y0 + 0.0005f, hw = HeadW / 2f;
            // блок на задней стенке
            // MagicBox терминала Ingenico (каталог ЗИП T-06039 с линейкой: 53×43 мм; место и поворот — фото 1 и видео): лежит лицом вверх, полукруглая
            // ребристая сторона — к задней стенке, два металлических гнезда — влево, разъём с гайкой и витой кабель терминала — вправо, висит на винте
            // в замочном отверстии. t — от задней кромки к двери, мм
            // наклон и место — по фото 1 (лицо видно ровно, переднего торца не видно) и видео: от дна поднимается стенка скобы 38 мм, на ней блок под 28°
            var gm = Group(g, "MagicBoxUnit"); gm.localPosition = new Vector3(0.0724f, y0 + 0.0430f, 0.1979f); gm.localRotation = Quaternion.Euler(-37.1f, 0, 0);
            float bx = 0f, by = 0f, bz = 0f; const float mbW = 0.0525f, mbH = 0.027f, mbD = 0.044f;
            float MT(float t) => bz + mbD / 2f - t * 0.001f;
            {
                var prof = new List<Vector2> { new Vector2(-0.0220f, -0.0135f), new Vector2(-0.0220f, 0.0100f), new Vector2(-0.0214f, 0.0120f), new Vector2(-0.0200f, 0.0131f), new Vector2(-0.0185f, 0.0135f) };
                for (int k = 0; k <= 10; k++) { float a = Mathf.PI / 2f * (1f - k / 10f); prof.Add(new Vector2(0.0125f + 0.0095f * Mathf.Cos(a), 0.0040f + 0.0095f * Mathf.Sin(a))); }
                prof.Add(new Vector2(0.0220f, -0.0060f)); prof.Add(new Vector2(0.0205f, -0.0110f)); prof.Add(new Vector2(0.0170f, -0.0135f));
                MeshObj(gm, "NetBox", AdmMeshKit.Prism("magicbox135", prof.ToArray(), mbW, 0.0008f), new Vector3(bx, by, bz), Quaternion.identity, "PlasticBlack", true);
                var rib = new List<Vector2> { new Vector2(0.0125f, 0.0040f) };
                for (int k = 0; k <= 9; k++) { float a = Mathf.PI / 2f * (0.97f - k / 9f * 1.05f); rib.Add(new Vector2(0.0125f + 0.0099f * Mathf.Cos(a), 0.0040f + 0.0099f * Mathf.Sin(a))); }
                var ribM = AdmMeshKit.Prism("magicbox_rib135", rib.ToArray(), 0.0010f, 0.0002f);
                for (int k = 0; k < 24; k++) MeshObj(gm, "MagicRib", ribM, new Vector3(bx - 0.0242f + k * 0.0021f, by, bz), Quaternion.identity, "PlasticBlack", false);
            }
            Decal(gm, "NetBoxFace", new Vector3(bx, by + 0.0137f, bz - 0.0030f), new Vector2(0.0515f, 0.0310f), "T_MagicBox", Quaternion.Euler(90, 0, 0));
            // винт с шайбой и хвостик замочного отверстия
            Cyl(gm, "MagicWasher", new Vector3(bx - 0.0005f, by + 0.0141f, MT(33f)), new Vector3(0.0092f, 0.0008f, 0.0092f), "Zinc");
            Cyl(gm, "MagicHead", new Vector3(bx - 0.0005f, by + 0.0150f, MT(33f)), new Vector3(0.0066f, 0.0014f, 0.0066f), "BoltBright");
            foreach (float qa in new[] { 38f, 128f }) Box(gm, "MagicCross", new Vector3(bx - 0.0005f, by + 0.0158f, MT(33f)), new Vector3(0.0044f, 0.0003f, 0.0011f), "SteelSatin", false, 0f).transform.localRotation = Quaternion.Euler(0, qa, 0);
            Box(gm, "MagicKeyhole", new Vector3(bx - 0.0005f, by + 0.0139f, MT(39.2f)), new Vector3(0.0031f, 0.0002f, 0.0036f), "Void", false, 0f);
            foreach (var (ta, tb) in new[] { (8.5f, 23f), (25.5f, 40f) })
            {   // гнёзда RJ в металлических экранах
                float zc2 = (MT(ta) + MT(tb)) / 2f, zl2 = (tb - ta) * 0.001f;
                Box(gm, "MagicJack", new Vector3(bx - mbW / 2f - 0.0008f, by - 0.0005f, zc2), new Vector3(0.0020f, 0.0140f, zl2), "Zinc", false, 0.0004f);
                Box(gm, "MagicJackHole", new Vector3(bx - mbW / 2f - 0.0019f, by - 0.0005f, zc2), new Vector3(0.0003f, 0.0105f, zl2 - 0.0030f), "Void", false, 0f);
            }
            Box(gm, "MagicPort", new Vector3(bx + mbW / 2f + 0.0006f, by - 0.0005f, MT(19.5f)), new Vector3(0.0016f, 0.0125f, 0.0150f), "Zinc", false, 0.0004f);
            Cyl(gm, "MagicNut", new Vector3(bx + mbW / 2f + 0.0034f, by + 0.0010f, MT(21f)), new Vector3(0.0046f, 0.0046f, 0.0046f), "Zinc", Quaternion.Euler(0, 0, 90));
            Cyl(gm, "MagicBoot", new Vector3(bx + mbW / 2f + 0.0040f, by + 0.0040f, MT(8f)), new Vector3(0.0078f, 0.0080f, 0.0078f), "PlasticBlack", Quaternion.Euler(0, 0, 90));
            Cyl(gm, "MagicBoot2", new Vector3(bx + mbW / 2f + 0.0105f, by + 0.0040f, MT(8f)), new Vector3(0.0066f, 0.0060f, 0.0066f), "PlasticBlack", Quaternion.Euler(0, 0, 90));
            // скоба (четыре ракурса крупно): лапка на дне с винтом, у сгиба яркая полоса; стойка в тени, над ней молотковая планка 18 мм, выше — тень под передним краем блока
            Box(g, "NetBoxTab", new Vector3(0.0726f, y0 + 0.0014f, 0.1562f), new Vector3(0.0500f, 0.0016f, 0.0205f), "SteelHammer", false, 0f);
            Box(g, "NetBoxPlate", new Vector3(0.0726f, y0 + 0.0084f, 0.1682f), new Vector3(0.0496f, 0.0150f, 0.0014f), "HeadInside", false, 0f);
            Box(g, "NetBoxFace2", new Vector3(0.0726f, y0 + 0.0280f, 0.1688f), new Vector3(0.0504f, 0.0268f, 0.0016f), "HammerDark", false, 0f);
            Box(g, "NetBoxLip", new Vector3(0.0726f, y0 + 0.0412f, 0.1722f), new Vector3(0.0522f, 0.0016f, 0.0080f), "PlasticSlateDark", false, 0.0006f);   // нижний передний край блока над стойкой
            Box(g, "NetBoxFaceEdge", new Vector3(0.0726f, y0 + 0.0147f, 0.1679f), new Vector3(0.0500f, 0.0005f, 0.0005f), "EdgeGlint", false, 0f);
            Box(g, "NetBoxFold", new Vector3(0.0726f, y0 + 0.0026f, 0.1648f), new Vector3(0.0496f, 0.0008f, 0.0021f), "FoldGlint", false, 0f);
            Cyl(g, "NetBoxScrew", new Vector3(0.0718f, y0 + 0.0030f, 0.1535f), new Vector3(0.0072f, 0.0016f, 0.0076f), "Zinc");
            Cyl(g, "NetBoxScrewHex", new Vector3(0.0718f, y0 + 0.0039f, 0.1535f), new Vector3(0.0028f, 0.0003f, 0.0030f), "Void");
            foreach (var (fbx, fbz) in new[] { (0.0213f, 0.1071f), (0.1505f, 0.1070f) }) { Cyl(g, "FloorBolt", new Vector3(fbx, yF + 0.0020f, fbz), new Vector3(0.0078f, 0.0034f, 0.0082f), "BoltDull"); Cyl(g, "FloorBoltTop", new Vector3(fbx, yF + 0.0039f, fbz), new Vector3(0.0062f, 0.0006f, 0.0065f), "BoltDull"); }
            void Cable(string n, Vector3[] pts, float r, string mat) => MeshObj(g, n, AdmMeshKit.Tube("rear_" + n, pts, r), Vector3.zero, Quaternion.identity, mat, false);
            // два белых кабеля слева проходят ПОД MagicBox, в гнёзда не идут (заказчик, 23.12): тонкий — дальше к правому пазу, толстый — к правому рельсу
            float cxw = hw - NicheD / 2f, cpw = NicheZ1 + 0.0015f;
            Cable("WhiteThin201", new[] { new Vector3(-0.0110f, y0 + 0.0400f, 0.1840f), new Vector3(0.0030f, y0 + 0.0405f, 0.1925f), new Vector3(0.0150f, y0 + 0.0370f, 0.1995f), new Vector3(0.0300f, y0 + 0.0320f, 0.2035f), new Vector3(0.0450f, y0 + 0.0260f, 0.2065f), new Vector3(0.0700f, y0 + 0.0215f, 0.2060f), new Vector3(0.0907f, y0 + 0.0230f, 0.2070f), new Vector3(0.1041f, y0 + 0.0250f, 0.2033f), new Vector3(0.1211f, y0 + 0.0250f, 0.2015f), new Vector3(0.1335f, y0 + 0.0250f, 0.2038f), new Vector3(0.1515f, y0 + 0.0250f, 0.2046f), new Vector3(0.1696f, y0 + 0.0250f, 0.2047f), new Vector3(0.1814f, y0 + 0.0240f, 0.2059f) }, 0.0018f, "White");   // за блоком идёт прямо к отгибу стенки паза (фото 1, видео 2 и 11 с)
            // толстый белый: слева под блоком, справа дугой к заднему концу правого рельса и под него (фото 1, видео 11,5–13,5 с)
            Cable("WhiteThick162", new[] { new Vector3(-0.0110f, y0 + 0.0400f, 0.1740f), new Vector3(0.0030f, y0 + 0.0390f, 0.1805f), new Vector3(0.0157f, y0 + 0.0340f, 0.1880f), new Vector3(0.0300f, y0 + 0.0270f, 0.1940f), new Vector3(0.0450f, y0 + 0.0160f, 0.1975f), new Vector3(0.0600f, y0 + 0.0080f, 0.1975f), new Vector3(0.0800f, y0 + 0.0120f, 0.1945f), new Vector3(0.0900f, y0 + 0.0215f, 0.1905f), new Vector3(0.0990f, y0 + 0.0215f, 0.1815f), new Vector3(0.1170f, y0 + 0.0120f, 0.1660f), new Vector3(0.1352f, y0 + 0.0055f, 0.1482f), new Vector3(0.1494f, y0 + 0.0055f, 0.1345f), new Vector3(0.1592f, y0 + 0.0060f, 0.1175f), new Vector3(0.1650f, y0 + 0.0065f, 0.1000f), new Vector3(0.1672f, y0 + 0.0060f, 0.0700f) }, 0.0033f, "White");
            // правее — гладкая чёрная стенка паза во всю высоту: кабели уходят в неё, снаружи их не видно (фото 1, видео 2; 4,5; 6,5; 11 и 14,5 с)
            // Сверено на пяти кадрах и v5_validator_pos_sensor_chains (24.12): стенка паза сзади высотой 60 мм и кончается в 21 мм от задней стенки, её край отогнут внутрь под 45° на 17 мм;
            // кабели огибают этот отгиб сзади и пропадают за ним. Сверху паз закрыт полкой
            Box(g, "NicheInnerRear", new Vector3(0.1788f, y0 + 0.0302f, 0.1478f), new Vector3(0.0014f, 0.0596f, 0.1070f), "ShelfBlack", false, 0f);
            Box(g, "NicheRearTop", new Vector3(0.1954f, y0 + 0.0594f, 0.1478f), new Vector3(0.0344f, 0.0014f, 0.1070f), "ShelfBlack", false, 0f);
            Box(g, "NicheRearBend", new Vector3(0.1719f, y0 + 0.0302f, 0.1952f), new Vector3(0.0178f, 0.0596f, 0.0014f), "HeadInside", false, 0f).transform.localRotation = Quaternion.Euler(0, -43.6f, 0);
            Box(g, "NicheRearBendGlint", new Vector3(0.1777f, y0 + 0.0302f, 0.2011f), new Vector3(0.0005f, 0.0580f, 0.0005f), "EdgeGlintDark", false, 0f);
            Cyl(g, "FloorGrommet", new Vector3(-0.0006f, y0 + 0.0011f, 0.1981f), new Vector3(0.016f, 0.0012f, 0.016f), "Rubber");
            // справа: чёрный (к круглому вводу) и белый (к прямоугольному окну) — к пластине паза подключения
            float cx = 0.2255f, cpz = NicheZ1 + 0.0015f;
            Cable("TermR201", new[] { new Vector3(0.1038f, y0 + 0.0510f, 0.2140f), new Vector3(0.1146f, y0 + 0.0515f, 0.2110f), new Vector3(0.1330f, y0 + 0.0535f, 0.2088f), new Vector3(0.1557f, y0 + 0.0560f, 0.2075f), new Vector3(0.1680f, y0 + 0.0575f, 0.2044f), new Vector3(0.1763f, y0 + 0.0560f, 0.2038f), new Vector3(0.1835f, y0 + 0.0460f, 0.2065f), new Vector3(0.1866f, y0 + 0.0340f, 0.2081f) }, 0.0020f, "CableGrey");   // тоньше: на видео 2 с ширина 3,5–4 мм
            // от бокового гнезда блока к той же стенке идут ещё два тонких чёрных кабеля (фото 1, видео 11 с)
            Cable("PortWire201a", new[] { new Vector3(0.1021f, y0 + 0.0320f, 0.2075f), new Vector3(0.1155f, y0 + 0.0315f, 0.2081f), new Vector3(0.1304f, y0 + 0.0330f, 0.2084f), new Vector3(0.1454f, y0 + 0.0370f, 0.2102f), new Vector3(0.1598f, y0 + 0.0430f, 0.2112f), new Vector3(0.1732f, y0 + 0.0450f, 0.2096f), new Vector3(0.1835f, y0 + 0.0400f, 0.2091f) }, 0.0009f, "CableGrey");
            Cable("PortWire201b", new[] { new Vector3(0.1021f, y0 + 0.0320f, 0.2044f), new Vector3(0.1175f, y0 + 0.0310f, 0.2045f), new Vector3(0.1371f, y0 + 0.0340f, 0.2049f), new Vector3(0.1557f, y0 + 0.0385f, 0.2057f), new Vector3(0.1722f, y0 + 0.0420f, 0.2059f), new Vector3(0.1835f, y0 + 0.0360f, 0.2070f) }, 0.0009f, "CableGrey");
            // белый сетевой — в чёрном литом хвостовике ≈33 мм у блока
            Cable("EthRBody201", new[] { new Vector3(0.0987f, y0 + 0.0388f, 0.1849f), new Vector3(0.1110f, y0 + 0.0388f, 0.1850f), new Vector3(0.1232f, y0 + 0.0386f, 0.1848f) }, 0.0046f, "PlasticBlack");
            Cable("EthRBoot201", new[] { new Vector3(0.1225f, y0 + 0.0386f, 0.1848f), new Vector3(0.1296f, y0 + 0.0382f, 0.1845f), new Vector3(0.1368f, y0 + 0.0377f, 0.1842f) }, 0.0031f, "PlasticBlack");
            for (int k = 0; k < 6; k++) Cyl(g, "EthRRib", new Vector3(0.1243f + k * 0.0023f, y0 + 0.0385f - k * 0.00014f, 0.1848f - k * 0.0001f), new Vector3(0.0084f - k * 0.0003f, 0.0012f, 0.0084f - k * 0.0003f), "PlasticBlack", Quaternion.Euler(0, 0, 90));   // ребристый хвостовик
            Cable("EthR201", new[] { new Vector3(0.1355f, y0 + 0.0378f, 0.1842f), new Vector3(0.1454f, y0 + 0.0365f, 0.1911f), new Vector3(0.1557f, y0 + 0.0355f, 0.1967f), new Vector3(0.1680f, y0 + 0.0345f, 0.2026f), new Vector3(0.1814f, y0 + 0.0330f, 0.2070f) }, 0.0028f, "White");
            // чёрный — из-под скобы дугой к правой стяжке площадки концевика и к его клеммам
            Cable("KdnWire151", new[] { new Vector3(0.0861f, y0 + 0.0183f, 0.1902f), new Vector3(0.0960f, y0 + 0.0200f, 0.1800f), new Vector3(0.1037f, y0 + 0.0180f, 0.1698f), new Vector3(0.1116f, y0 + 0.0120f, 0.1545f), new Vector3(0.1184f, y0 + 0.0070f, 0.1306f), new Vector3(0.1189f, y0 + 0.0060f, 0.1021f), new Vector3(0.1148f, y0 + 0.0070f, 0.0796f), new Vector3(0.1081f, y0 + 0.0150f, 0.0612f), new Vector3(0.1035f, y0 + 0.0320f, 0.0500f), new Vector3(0.1015f, y0 + 0.0400f, 0.0400f) }, 0.0027f, "CableBlack");
            // второй чёрный, толще — из-под скобы вниз-влево под площадку концевика, мимо левой стяжки
            Cable("LoomBlack162", new[] { new Vector3(0.0820f, y0 + 0.0137f, 0.1896f), new Vector3(0.1013f, y0 + 0.0117f, 0.1788f), new Vector3(0.0992f, y0 + 0.0078f, 0.1602f), new Vector3(0.0915f, y0 + 0.0065f, 0.1348f), new Vector3(0.0770f, y0 + 0.0075f, 0.0977f),
                new Vector3(0.0694f, y0 + 0.0065f, 0.0717f), new Vector3(0.0680f, y0 + 0.0060f, 0.0360f), new Vector3(0.0687f, y0 + 0.0060f, -0.0017f), new Vector3(0.0651f, y0 + 0.0060f, -0.0232f), new Vector3(0.0621f, y0 + 0.0015f, -0.0421f), new Vector3(0.0616f, y0 - 0.0235f, -0.0498f) }, 0.0043f, "CableBlack");
            // тонкая чёрная петля справа и два чёрных хвоста слева от скобы (фото 1)
            Cable("ThinLoop143", new[] { new Vector3(0.0840f, y0 + 0.0216f, 0.1883f), new Vector3(0.0989f, y0 + 0.0229f, 0.1806f), new Vector3(0.1085f, y0 + 0.0236f, 0.1717f), new Vector3(0.1265f, y0 + 0.0236f, 0.1678f), new Vector3(0.1406f, y0 + 0.0269f, 0.1687f), new Vector3(0.1472f, y0 + 0.0309f, 0.1761f), new Vector3(0.1399f, y0 + 0.0361f, 0.1824f) }, 0.0011f, "CableBlack");
            Cable("TailL162a", new[] { new Vector3(0.0620f, y0 + 0.0140f, 0.1800f), new Vector3(0.0465f, y0 + 0.0115f, 0.1745f), new Vector3(0.0330f, y0 + 0.0070f, 0.1722f), new Vector3(0.0190f, y0 + 0.0040f, 0.1695f), new Vector3(0.0100f, y0 + 0.0022f, 0.1655f) }, 0.0014f, "CableGrey");
            Cable("TailL162b", new[] { new Vector3(0.0620f, y0 + 0.0100f, 0.1765f), new Vector3(0.0465f, y0 + 0.0080f, 0.1700f), new Vector3(0.0340f, y0 + 0.0050f, 0.1672f), new Vector3(0.0205f, y0 + 0.0030f, 0.1625f), new Vector3(0.0110f, y0 + 0.0020f, 0.1580f) }, 0.0014f, "CableGrey");
            // шпилька заземления и знак
            float gx = 0.1019f, gz = 0.1198f;   // фото 1 (21.12) крупно
            // шпилька «земли» (фото 1 и v5_validator_pos_sensor_chains крупно): гайка с юбкой-шайбой, в середине торец шпильки; два кольцевых наконечника — у кольца виден металл, дальше красная гильза
            Cyl(g, "GroundStud", new Vector3(gx, yF + 0.0060f, gz), new Vector3(0.0050f, 0.0120f, 0.0050f), "Brass");
            { var hx = new Vector2[6]; for (int k = 0; k < 6; k++) hx[k] = new Vector2(Mathf.Cos(k * Mathf.PI / 3f), Mathf.Sin(k * Mathf.PI / 3f)) * 0.0056f; MeshObj(g, "GroundNut", AdmMeshKit.Plate("ground_nut200", hx, 0.0062f, 'y'), new Vector3(gx, yF + 0.0093f, gz), Quaternion.Euler(0, 12f, 0), "BoltBright", false); }
            Cyl(g, "GroundNutBore", new Vector3(gx, yF + 0.0125f, gz), new Vector3(0.0066f, 0.0003f, 0.0066f), "Void"); Cyl(g, "GroundStudEnd", new Vector3(gx, yF + 0.0127f, gz), new Vector3(0.0052f, 0.0003f, 0.0052f), "Brass");
            Cyl(g, "GroundSkirt", new Vector3(gx, yF + 0.0062f, gz), new Vector3(0.0122f, 0.0012f, 0.0122f), "BoltBright"); Cyl(g, "GroundWasher", new Vector3(gx, yF + 0.0051f, gz), new Vector3(0.0136f, 0.0010f, 0.0136f), "Zinc");
            foreach (var (ln, la, ly) in new[] { ("LugYellow", 35f, 0.0062f), ("LugYG", 6f, 0.0042f) })
            {
                var ld = new Vector3(Mathf.Cos(la * Mathf.Deg2Rad), 0f, Mathf.Sin(la * Mathf.Deg2Rad)); var lq = Quaternion.LookRotation(ld, Vector3.up); var lo = new Vector3(gx, yF + ly, gz);
                Box(g, ln + "Tongue", lo + ld * 0.0062f, new Vector3(0.0056f, 0.0009f, 0.0060f), "BoltBright", false, 0f).transform.localRotation = lq;
                Cyl(g, ln, lo + ld * 0.0113f, new Vector3(0.0054f, 0.0068f, 0.0054f), "LugRed", lq * Quaternion.Euler(90f, 0f, 0f));
            }
            Cable("WireYellow162", new[] { new Vector3(0.1169f, yF + 0.0075f, 0.1315f), new Vector3(0.1245f, y0 + 0.0065f, 0.1425f), new Vector3(0.1323f, y0 + 0.0050f, 0.1543f), new Vector3(0.1394f, y0 + 0.0040f, 0.1750f), new Vector3(0.1380f, y0 + 0.0040f, 0.1875f), new Vector3(0.1300f, y0 + 0.0040f, 0.1960f), new Vector3(0.1120f, y0 + 0.0045f, 0.2030f), new Vector3(0.0900f, y0 + 0.0060f, 0.2050f), new Vector3(0.0650f, y0 + 0.0080f, 0.2050f), new Vector3(0.0420f, y0 + 0.0140f, 0.2020f), new Vector3(0.0220f, y0 + 0.0240f, 0.1940f), new Vector3(0.0040f, y0 + 0.0320f, 0.1840f), new Vector3(-0.0110f, y0 + 0.0340f, 0.1770f) }, 0.0015f, "WireYellow");   // под MagicBox, а не в него (заказчик, 23.12)
            Cable("WireYG162", new[] { new Vector3(0.1204f, yF + 0.0045f, 0.1222f), new Vector3(0.1455f, y0 + 0.0090f, 0.1233f), new Vector3(0.1583f, y0 + 0.0100f, 0.1210f), new Vector3(0.1697f, y0 + 0.0090f, 0.1135f), new Vector3(0.1803f, y0 + 0.0060f, 0.1002f), new Vector3(0.1843f, y0 + 0.0060f, 0.0822f) }, 0.0015f, "WireYG");
            Cyl(g, "WireYGSleeve", new Vector3(0.1222f, yF + 0.0046f, 0.1223f), new Vector3(0.0042f, 0.0058f, 0.0042f), "LugRed", Quaternion.Euler(0, 0, 90)); Cyl(g, "WireYellowSleeve", new Vector3(0.1176f, yF + 0.0074f, 0.1326f), new Vector3(0.0036f, 0.0034f, 0.0036f), "LugRed", Quaternion.Euler(90, 35, 0));
            Decal(g, "GroundSign", new Vector3(0.0911f, yF + 0.0004f, 0.0899f), new Vector2(0.0206f, 0.0206f), "T_GroundSign", Quaternion.Euler(90, 0, 0), true);   // ≈57 мм за концевиком (видео 12,5–13,5 с)
            // белое крестовое крепление стяжки, шлейф с колодкой и отверстие в дне
            // (фото сверху 21.12 и видео 2 с: крест повёрнут на 15°, жгут в чёрной оплётке, в просветах видны серо-фиолетовые жилы, под ним чёрная колодка 28×32 мм)
            float tx = 0.0205f, tz = 0.1405f;
            MeshObj(g, "TieMount", AdmMeshKit.Plate("tie_mount159", Mm(9.4f, 150.9f, 12.2f, 154.9f, 17.8f, 156.8f, 21.1f, 151.6f, 24.3f, 153.6f, 29.0f, 156.5f, 36.4f, 148.2f, 33.2f, 144.7f, 40.0f, 138.4f, 33.5f, 133.0f, 28.0f, 138.2f, 20.6f, 132.3f, 24.8f, 125.1f, 17.0f, 117.2f, 3.5f, 134.2f, 12.3f, 141.6f), 0.0050f, 'y'), new Vector3(0, yF + 0.0085f, -0.0008f), Quaternion.identity, "Capron", false);   // белый капроновый зажим: контур обведён по фото 1, проверен по видео 6,5 и 14,5 с
            Cable("RibbonFeed165", new[] { new Vector3(0.0036f, y0 + 0.0137f, 0.1904f), new Vector3(0.0093f, y0 + 0.0115f, 0.1686f), new Vector3(0.0150f, y0 + 0.0044f, 0.1530f), new Vector3(tx, yF + 0.0040f, tz), new Vector3(0.0334f, y0 + 0.0085f, 0.1247f) }, 0.0042f, "Cloth");
            string[] rc = { "WirePurple", "WireGrey", "White", "WirePurple", "WirePink", "WireGrey", "White", "WirePurple" };
            for (int k = 0; k < rc.Length; k++)
            {
                float o = (k - 3.5f) * 0.0011f;
                float xe = 0.0385f + k / 7f * 0.0145f;   // жилы расходятся веером из жгута к колодке (фото 1 крупно)
                Cable("Ribbon162" + k, new[] { new Vector3(0.0385f + o * 0.35f, y0 + 0.0100f, 0.1256f - o * 0.3f), new Vector3((0.0388f + xe) / 2f, y0 + 0.0120f, 0.1196f), new Vector3(xe, y0 + 0.0100f, 0.1130f) }, 0.0006f, rc[k]);
            }
            // в дне отверстие Ø29 мм, в него наклонно уходит чёрный разъём жгута 24 мм шириной с защёлкой; из-под него в отверстии видны два белых провода (фото 1, видео 11 с; само отверстие
            // крупно — v5_validator_pos_sensor_chains)
            Cyl(g, "RibbonBHoleRim", new Vector3(0.0469f, yF + 0.0001f, 0.0986f), new Vector3(0.0318f, 0.0003f, 0.0326f), "EdgeGlintDark");
            Cyl(g, "RibbonBHole", new Vector3(0.0469f, yF + 0.0002f, 0.0986f), new Vector3(0.0299f, 0.0004f, 0.0307f), "Void");
            {
                var plug = Group(g, "RibbonBPlug"); plug.localPosition = new Vector3(0.0474f, yF + 0.0028f, 0.1056f); plug.localRotation = Quaternion.LookRotation(new Vector3(0, 0.0125f, 0.0240f), Vector3.up);
                Box(plug, "RibbonBPlugBody", Vector3.zero, new Vector3(0.0247f, 0.0100f, 0.0300f), "ShelfBlack", false, 0.0012f);
                Box(plug, "RibbonBPlugLatch", new Vector3(0.0006f, 0.0054f, 0.0070f), new Vector3(0.0054f, 0.0014f, 0.0150f), "ShelfBlack", false, 0.0004f);
                foreach (float pgx in new[] { -0.0074f, 0.0080f }) Box(plug, "RibbonBPlugRib", new Vector3(pgx, 0.0052f, 0.0060f), new Vector3(0.0012f, 0.0008f, 0.0170f), "ShelfBlack", false, 0f);
            }
            foreach (var (wa, wb, wr, wm) in new[] { (new Vector2(0.0560f, 0.0922f), new Vector2(0.0470f, 0.0846f), 0.0009f, "White"), (new Vector2(0.0535f, 0.0926f), new Vector2(0.0446f, 0.0850f), 0.0008f, "White"), (new Vector2(0.0505f, 0.0924f), new Vector2(0.0428f, 0.0860f), 0.0006f, "WirePurple") })
                Cable("RibbonBWire" + wr * 10000f + wa.x, new[] { new Vector3(wa.x, yF + 0.0012f, wa.y), new Vector3((wa.x + wb.x) / 2f, yF + 0.0012f, (wa.y + wb.y) / 2f), new Vector3(wb.x, yF + 0.0006f, wb.y) }, wr, wm);
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) if (c.gameObject.name != "NetBox") UnityEngine.Object.DestroyImmediate(c);
        }

        /// <summary>
        /// Валидатор Moniron (по видео заказчика 21.12.2026: снятый валидатор, крышка тракта раскрыта). Габарит 120×85×300,
        /// вход купюр спереди (−Z), разъёмы сзади (+Z). Нижняя половина — монтажная плита с надписью MONIRON, боковины,
        /// нижняя сторона тракта (ролики, стекло CIS, окна датчиков). Верхняя половина — откидная крышка тракта (шарнир у задней
        /// панели): верх со ступенью и прорезями у входа, знак «V», наклейка со штрихкодом; спереди серая рукоятка (ставится вызывающим кодом);
        /// снизу — верхняя сторона тракта (ролики, линейка CIS, датчики). Задняя панель — табличка, USB-B, разъём 2×5, плата DIP.
        /// </summary>
        // валидатор длиннее прежнего на 8,7 мм (видео 2 с при закрытой зоне, фото 1 и 2 сверху при выдвинутой — сходятся до 1 мм)
        const float ValExt = 0.0087f, ValUnder = 0.0110f;   // ValUnder — запас, уходящий под рукоятку и панель: они сзади открыты
        static Transform BuildValidator(Transform val)
        {
            const float W = 0.131f, WL = 0.1105f, H = 0.085f, L = 0.30f, hy = H / 2f, hz = L / 2f, t = 0.004f, sj = hy - 0.020f;   // sj — плоскость разъёма корпус/крышка
            // ---- нижняя половина (неподвижна относительно валидатора)
            Box(val, "BasePlate", new Vector3(0, -hy + 0.002f, 0), new Vector3(W, 0.004f, L), "ValidatorBlack", true, 0.002f);
            // вдавленная надпись MONIRON — на левом боку, 131×12,6 мм, верх в 20 мм от верхней кромки (каталог T-06767; её же видно на фото 2 над боковиной зоны)
            const float WX = 0.0019f;   // левый бок стоит на 1,9 мм дальше от оси, чем правый (три ракурса)
            Decal(val, "SideMark", new Vector3(-W / 2f - WX - 0.0008f, 0.0157f, -0.0943f), new Vector2(0.1315f, 0.0126f), "T_ValSideMark", Quaternion.Euler(0, 90f, 0), true);
            foreach (float sx in new[] { -1f, 1f })
                Box(val, "SideLow", new Vector3(sx * (W / 2f + (sx < 0f ? WX : 0f) - t / 2f), (sj - hy) / 2f, 0), new Vector3(t, sj + hy - 0.002f, L - 0.006f), "ValidatorBlack", true, 0.0015f);
            Box(val, "FrontLow", new Vector3(0, -hy + 0.016f, -hz + 0.002f), new Vector3(W, 0.024f, 0.004f), "ValidatorBlack", false, 0.0015f);
            Box(val, "RearBlock", new Vector3(0, (sj - hy) / 2f, hz - 0.016f), new Vector3(W - 2 * t, sj + hy, 0.026f), "ValidatorBlack", false, 0.002f);
            Box(val, "TractLow", new Vector3(0, sj - 0.005f, -0.0460f), new Vector3(W - 2 * t - 0.002f, 0.002f, L - 0.118f), "PlasticDark", false, 0.0005f);
            foreach (float rz in new[] { -0.088f, -0.028f, 0.032f })
                foreach (float rx in new[] { -0.026f, 0.026f })
                    Cyl(val, "RollerLow", new Vector3(rx, sj - 0.0045f, rz), new Vector3(0.011f, 0.007f, 0.011f), "Rubber", Quaternion.Euler(0, 0, 90));
            Box(val, "CisGlassLow", new Vector3(0, sj - 0.0035f, -0.112f), new Vector3(W - 0.022f, 0.002f, 0.012f), "CisGlass", false, 0.0005f);
            foreach (float sx in new[] { -0.036f, 0.036f })
            {
                Box(val, "SensorStLow", new Vector3(sx, sj - 0.0038f, -0.132f), new Vector3(0.006f, 0.0015f, 0.006f), "White", false, 0.0005f);
                Box(val, "SensorEndLow", new Vector3(sx, sj - 0.0038f, 0.0300f), new Vector3(0.006f, 0.0015f, 0.006f), "White", false, 0.0005f);
            }

            // передний конец валидатора уходит под лицевую панель: просвета между ними нет (фото v5_top_zones_full_out и 21.12)
            Box(val, "FrontUnderPanel", new Vector3(0, -0.0025f, -hz - (ValExt + ValUnder) / 2f), new Vector3(WL, H - 0.007f, ValExt + ValUnder + 0.002f), "ValidatorBlack", false, 0f);
            foreach (float sx in new[] { -1f, 1f }) Box(val, "SideHighFront", new Vector3(sx * (W / 2f + (sx < 0f ? WX / 2f : 0f) - ((W - WL) / 2f - 0.001f) / 2f), -0.0004f, -hz - (ValExt + ValUnder) / 2f), new Vector3((W - WL) / 2f - 0.001f + (sx < 0f ? WX : 0f), H, ValExt + ValUnder + 0.002f), "ValidatorBlack", false, 0f);
            // ---- неподвижный задний блок сверху (≈45 мм, с тёмным окном) — по видео крышка тракта крепится перед ним, не на самом торце
            const float RB = 0.0723f;    // шарнир крышки тракта ≈5 см от заднего торца (уточнение заказчика)
            // поверх — чёрная металлическая рамка (молотковая эмаль, фото 22.12 и v5_top_zones_full_out): 3 винта слева,
            // белый микровыключатель с роликом на левой кромке, белые стяжки
            // видео 22.12 (0 с и 10 с): рамка ≈100 мм вдоль и ≈120 мм поперёк, заходит ≈5 см за торец валидатора и загнута
            // вниз по заднему краю; спереди большое окно ≈100×36 мм; 4 винта: два у переднего края по бокам, два сзади слева
            // плита с выступом ниже крышки тракта на 10 мм и ниже передней поперечины на 26 мм (два фото сверху и видео 8,5–14,5 с): выдвигаясь, уходит ПОД поперечину
            const float hp = hy - 0.0068f;   // шесть ракурсов вместе (24 точки): от дна верх крышки 97 мм, плиты 92, полки за окном 70, платы 73
            const float rf0 = 0.0960f, rfL = 0.0867f, rfW = 0.1257f, rfX = -0.00135f;
            // форма рамки сверху (видео 22.12: 2 с — закрыта, 8,5 с — выдвигается): на всю ширину только ≈68 мм от переднего края,
            // дальше назад — лишь левый «язык» ≈40 мм шириной до 100 мм со скруглённым внутренним углом; справа сзади открыто
            // (видны шестерни каретки, знак заземления, стяжки)
            const float rfM = 0.0602f, rfT = 0.0359f;
            float rxl = rfX - rfW / 2f;
            // передняя часть — П-образная: окно 96×27 мм открыто к валидатору, по бокам две лапки с винтами (видео 2 с)
            const float wnd = 0.0280f, wl = -0.0505f, wr = 0.0480f;
            float rxr = rxl + rfW;
            {
                // задний блок под рамкой: вокруг окна, само окно — глубокий проём
                float c0 = hz - RB, cy = hp - 0.0135f, lowY = 0.0200f, w1 = 0.0889f, w2 = rf0 + wnd - 0.0015f;
                // между плечами и полкой — тёмный провал: видны два белых штырька в 51 мм от дна (четыре кадра видео сошлись до 1 пикселя) и головки винтов на торце плеч
                Box(val, "RearCap", new Vector3(0, lowY - 0.0415f, (c0 + 0.1205f) / 2f), new Vector3(W - 0.004f, 0.022f, 0.1205f - c0), "ShelfBlack", true, 0f);
                foreach (float px in new[] { -0.0572f, -0.0312f }) { Cyl(val, "RearPeg", new Vector3(px, -0.0036f, 0.0945f), new Vector3(0.0019f, 0.0070f, 0.0019f), "White", Quaternion.Euler(90, 0, 0)); Cyl(val, "RearPegHead", new Vector3(px, -0.0036f, 0.0917f), new Vector3(0.0030f, 0.0030f, 0.0030f), "White", Quaternion.Euler(90, 0, 0)); }
                foreach (float px in new[] { -0.0447f, 0.0419f }) Cyl(val, "ShoulderScrew", new Vector3(px, 0.0362f, 0.0795f), new Vector3(0.0030f, 0.0020f, 0.0030f), "White", Quaternion.Euler(90, 0, 0));
                Box(val, "RearCap", new Vector3(0.0015f, cy - 0.001f, (w2 + hz) / 2f), new Vector3(0.1210f, 0.025f, hz - w2), "PcbBlack", true, 0f);
                // рамка — один лист: П-образный перед с двумя лапками, сзади слева язык, переход к нему по дуге R≈18 мм (фото 2 крупно)
                const float rr = 0.0145f;
                var rf = new List<Vector2> { new Vector2(rxl, rf0), new Vector2(wl, rf0), new Vector2(wl, rf0 + wnd), new Vector2(wr, rf0 + wnd), new Vector2(wr, rf0), new Vector2(rxr, rf0) };
                foreach (var (qx, qz) in new[] { (0f, 0.0300f), (-0.0006f, 0.0360f), (-0.0024f, 0.0428f), (-0.0058f, 0.0498f), (-0.0103f, 0.0552f), (-0.0150f, 0.0588f), (-0.0195f, 0.0602f) }) rf.Add(new Vector2(rxr + qx, rf0 + qz));   // правый задний угол — пологая дуга почти на 30 мм (видео 2; 4,5; 6,5; 11 и 14,5 с, развёртка по плоскости плиты)
                for (int k = 0; k <= 8; k++) { float a = k / 8f * Mathf.PI / 2f; rf.Add(new Vector2(rxl + rfT + rr - rr * Mathf.Sin(a), rf0 + rfM + rr - rr * Mathf.Cos(a))); }
                rf.Add(new Vector2(rxl + rfT, rf0 + rfL)); rf.Add(new Vector2(rxl, rf0 + rfL));
                MeshObj(val, "RearFrame", AdmMeshKit.Plate("val_rear_frame168", rf.ToArray(), 0.0018f, 'y'), new Vector3(0, hp + 0.0009f, 0), Quaternion.identity, "HeadTop", false);
                {   // за окном не дыра: лист отогнут вниз на 22 мм, полкой вперёд на 30 мм, передний край полки тоже подогнут; по бокам прорези 1,4 мм (замечание заказчика 23.12, шесть ракурсов)
                    const float zf = 0.1205f, zs = 0.0924f, Ro = 0.0035f, ri = 0.0015f, th = 0.0018f; float yt = hp + 0.0018f, ys = 0.0155f, tx = (wl + wr) / 2f, tw = wr - wl - 0.0028f;
                    Vector2 A(float cz, float cyy, float rad, float deg) => new Vector2(cz + rad * Mathf.Cos(deg * Mathf.Deg2Rad), cyy + rad * Mathf.Sin(deg * Mathf.Deg2Rad));
                    var bend = new List<Vector2>(); var body = new List<Vector2>(); var lip = new List<Vector2>();
                    for (int k = 0; k <= 6; k++) bend.Add(A(zf + Ro, yt - Ro, Ro, 90f + 15f * k));
                    for (int k = 6; k >= 0; k--) bend.Add(A(zf + Ro, yt - Ro, Ro - th, 90f + 15f * k));
                    body.Add(new Vector2(zf, yt - Ro)); for (int k = 0; k <= 4; k++) body.Add(A(zf - ri, ys + ri, ri, -22.5f * k));
                    body.Add(new Vector2(zs + Ro, ys)); body.Add(new Vector2(zs + Ro, ys - th)); for (int k = 4; k >= 0; k--) body.Add(A(zf - ri, ys + ri, ri + th, -22.5f * k)); body.Add(new Vector2(zf + th, yt - Ro));
                    for (int k = 0; k <= 6; k++) lip.Add(A(zs + Ro, ys - Ro, Ro, 90f + 15f * k)); lip.Add(new Vector2(zs, ys - Ro - 0.003f)); lip.Add(new Vector2(zs + th, ys - Ro - 0.003f));
                    for (int k = 6; k >= 0; k--) lip.Add(A(zs + Ro, ys - Ro, Ro - th, 90f + 15f * k));
                    MeshObj(val, "RearShelfBend", AdmMeshKit.Plate("val_shelf_bend162", bend.ToArray(), tw, 'x'), new Vector3(tx, 0, 0), Quaternion.identity, "ShelfBlack", false);
                    MeshObj(val, "RearShelf", AdmMeshKit.Plate("val_shelf_body162", body.ToArray(), tw, 'x'), new Vector3(tx, 0, 0), Quaternion.identity, "ShelfBlack", false);
                    MeshObj(val, "RearShelfLip", AdmMeshKit.Plate("val_shelf_lip162", lip.ToArray(), tw, 'x'), new Vector3(tx, 0, 0), Quaternion.identity, "ShelfBlack", false);
                    // светлая молотковая кромка сгиба по заднему краю окна и такая же по переднему краю полки, внутри окна — ровная чернота (шесть ракурсов, замечание заказчика 23.12)
                    Box(val, "WindowGlint", new Vector3(tx, yt + 0.0002f, zf + 0.0012f), new Vector3(tw, 0.0004f, 0.0015f), "FoldGlint", false, 0f);
                    Box(val, "ShelfGlint", new Vector3(tx, ys + 0.0001f, zs + 0.0014f), new Vector3(tw, 0.0004f, 0.0020f), "FoldGlint", false, 0f);
                }
                foreach (var (la, lb) in new[] { (rxl, wl), (wr, rxr) }) Box(val, "RearFrameLapFlange", new Vector3((la + lb) / 2f, hp - 0.0118f, rf0 - 0.0016f), new Vector3(lb - la, 0.0230f, 0.0018f), "ShelfBlack", false, 0f);   // лапки спереди отогнуты вниз (фото 2 крупно)
                foreach (var (la, lb) in new[] { (rxl, wl), (wr, rxr) }) { Box(val, "LapFold", new Vector3((la + lb) / 2f, hp + 0.0008f, rf0 - 0.0012f), new Vector3(lb - la, 0.0018f, 0.0026f), "FoldGlint", false, 0.0006f); Box(val, "LapGroove", new Vector3((la + lb) / 2f, hp + 0.0019f, rf0 + 0.0010f), new Vector3(lb - la - 0.001f, 0.0002f, 0.0008f), "Void", false, 0f); }   // сгиб лапки вниз: светлая полоса 2,6 мм и тень над ней (видео 2; 4,5; 6,5; 11 и 14,5 с)
                foreach (float qx in new[] { -0.0100f, 0.0367f })
                {
                    Box(val, "RearFrameHole", new Vector3(qx, hp + 0.0018f, rf0 + 0.0520f), new Vector3(0.0053f, 0.0003f, 0.0034f), "Void", false, 0f);
                    if (qx < 0f) Cyl(val, "RearFrameHoleEnd", new Vector3(qx, hp + 0.0018f, rf0 + 0.0503f), new Vector3(0.0053f, 0.0003f, 0.0054f), "Void");
                    else Box(val, "RearFrameHoleEnd", new Vector3(qx, hp + 0.0018f, rf0 + 0.0490f), new Vector3(0.0053f, 0.0003f, 0.0030f), "Void", false, 0f);
                }
                foreach (float qz in new[] { 0.0440f, 0.0717f })
                {
                    Box(val, "RearFrameSlot", new Vector3(-0.0429f, hp + 0.0018f, rf0 + qz), new Vector3(0.0134f, 0.0003f, 0.0032f), "Void", false, 0f);
                    foreach (float se in new[] { -0.0067f, 0.0067f }) Cyl(val, "RearFrameSlotEnd", new Vector3(-0.0429f + se, hp + 0.0018f, rf0 + qz), new Vector3(0.0032f, 0.0003f, 0.0032f), "Void");
                }
            }
            Box(val, "RearFrameFlange", new Vector3((rxl + rfT + rxr) / 2f - 0.0035f, hp - 0.0125f, rf0 + rfM - 0.0009f), new Vector3(rfW - rfT - 0.0360f, 0.023f, 0.0018f), "SteelHammer", false, 0.0005f);
            Box(val, "RearFrameFlange", new Vector3(rxl + rfT / 2f, hp - 0.0115f, rf0 + rfL - 0.0009f), new Vector3(rfT, 0.025f, 0.0018f), "SteelHammer", false, 0.0005f);
            foreach (var (sx, sz) in new[] { (-0.0583f, 0.0089f), (0.0560f, 0.0094f), (-0.0426f, 0.0432f), (-0.0423f, 0.0705f) })
                PanScrew(val, "RearFrameScrew", new Vector3(sx, hp + 0.0018f, rf0 + sz), sx > -0.05f && sx < 0f ? 0.0106f : 0.0098f, sx * 3000f);
            // слева от рамки — кремовый ролик на тонком пруте (фото сверху 21.12, 12:22, крупно; видео 2 с): слева скруглён, Ø9 мм, справа вилка,
            // от неё назад прут ≈31 мм к чёрному рычагу
            {
                float rlx = -W / 2f - 0.0104f, rlz = 0.1177f, rly = hp - 0.0095f;   // по семи ракурсам: на 2 мм дальше назад и левее, на 2 мм выше
                Cyl(val, "Roller", new Vector3(rlx, rly + 0.0023f, rlz), new Vector3(0.0092f, 0.0034f, 0.0090f), "White");
                Box(val, "RollerFork", new Vector3(rlx + 0.0036f, rly + 0.0022f, rlz + 0.0001f), new Vector3(0.0066f, 0.0034f, 0.0086f), "White", false, 0.0008f);
                Cyl(val, "RollerPin", new Vector3(rlx - 0.0003f, rly + 0.0041f, rlz), new Vector3(0.0022f, 0.0003f, 0.0022f), "Cream");
                Box(val, "RollerTail", new Vector3(rlx + 0.0040f, rly - 0.0004f, rlz - 0.0049f), new Vector3(0.0036f, 0.0022f, 0.0016f), "White", false, 0.0004f);
                MeshObj(val, "RollerRod", AdmMeshKit.Tube("val_roller_rod165", new[] { new Vector3(rlx + 0.0068f, rly + 0.0022f, rlz + 0.0040f), new Vector3(rlx + 0.0089f, rly + 0.0060f, rlz + 0.0200f), new Vector3(rlx + 0.0110f, rly + 0.0098f, rlz + 0.0360f) }, 0.0007f, 6, 6), Vector3.zero, Quaternion.identity, "White", false);   // прямой прут до края плиты
            }
            // белая стяжка на задней кромке рамки; жгут цепи огибает рамку справа и уходит под её передний край в белом хомуте
            // стяжка: скруглённая головка 8,5 мм плавно сужается в хвост 5,5 мм (видео 2; 4,5 и 11 с, развёртка по плоскости плиты)
            MeshObj(val, "RearClip", AdmMeshKit.Plate("val_rear_clip179", new[] { new Vector2(-0.0036f, 0.0058f), new Vector2(-0.0026f, 0.0071f), new Vector2(-0.0010f, 0.0076f), new Vector2(0.0024f, 0.0076f), new Vector2(0.0038f, 0.0070f), new Vector2(0.0046f, 0.0056f), new Vector2(0.0045f, 0.0030f), new Vector2(0.0032f, -0.0022f), new Vector2(0.0028f, -0.0095f), new Vector2(0.0018f, -0.0109f), new Vector2(-0.0012f, -0.0111f), new Vector2(-0.0024f, -0.0100f), new Vector2(-0.0024f, -0.0022f), new Vector2(-0.0037f, 0.0030f) }, 0.0024f, 'y'), new Vector3(0.0379f, hp + 0.0033f, 0.1578f), Quaternion.identity, "Capron", false);
            Box(val, "RearClip", new Vector3(0.0384f, hp + 0.0050f, 0.1622f), new Vector3(0.0066f, 0.0030f, 0.0062f), "Capron", false, 0.0012f);
            MeshObj(val, "RearCableThin", AdmMeshKit.Tube("val_rear_thin169", new[] { new Vector3(0.0385f, hp + 0.0030f, 0.1590f), new Vector3(0.0450f, hp + 0.0036f, 0.1585f), new Vector3(0.0530f, hp + 0.0036f, 0.1618f), new Vector3(0.0605f, hp + 0.0020f, 0.1660f), new Vector3(0.0690f, hy - 0.0080f, 0.1700f) }, 0.0016f, 8, 5), Vector3.zero, Quaternion.identity, "Cloth", false);   // тонкий провод от стяжки плиты к концевику цепи (видео 2; 11 и 14,5 с)
            // жгут из концевика цепи к проёму за валидатором: ось снята по четырём ракурсам вместе (24.12, до 1,5 мм), прежде шёл на 5–6 мм левее
            MeshObj(val, "RearHarness", AdmMeshKit.Tube("val_rear_harness206", new[] { new Vector3(0.0749f, 0.0285f, 0.1543f), new Vector3(0.0741f, 0.0260f, 0.1416f), new Vector3(0.0752f, 0.0220f, 0.1278f), new Vector3(0.0762f, 0.0180f, 0.1135f), new Vector3(0.0756f, 0.0173f, 0.1045f), new Vector3(0.0724f, 0.0187f, 0.0959f), new Vector3(0.0681f, 0.0221f, 0.0891f), new Vector3(0.0590f, 0.0271f, 0.0853f), new Vector3(0.0458f, 0.0315f, 0.0841f), new Vector3(0.0350f, 0.0345f, 0.0865f), new Vector3(0.0322f, hp - 0.0012f, 0.0878f), new Vector3(0.0275f, hp - 0.0050f, 0.0887f), new Vector3(0.0262f, hp - 0.0140f, 0.0889f), new Vector3(0.0262f, hp - 0.0235f, 0.0889f) }, 0.0038f), Vector3.zero, Quaternion.identity, "Braid", false);
            // белая стяжка на конце жгута: обмотка с замком, от неё вперёд петля и хвост над жёлобом (точки сняты с фото 1 и видео 6,5 и 14,5 с)
            MeshObj(val, "RearTieLabel", AdmMeshKit.Tube("val_tie_label169", new[] { new Vector3(0.0352f, hp - 0.0006f, 0.0874f), new Vector3(0.0318f, hp - 0.0012f, 0.0879f), new Vector3(0.0284f, hp - 0.0040f, 0.0886f) }, 0.0048f, 14, 5), Vector3.zero, Quaternion.identity, "Capron", false);
            MeshObj(val, "RearTie", AdmMeshKit.Tube("val_rear_tie169", new[] { new Vector3(0.0300f, hp + 0.0040f, 0.0897f), new Vector3(0.0252f, hp + 0.0040f, 0.0879f), new Vector3(0.0212f, hp + 0.0036f, 0.0839f), new Vector3(0.0204f, hp + 0.0030f, 0.0803f), new Vector3(0.0222f, hp + 0.0024f, 0.0798f) }, 0.0012f, 8, 6), Vector3.zero, Quaternion.identity, "White", false);
            Box(val, "RearTieHead", new Vector3(0.0300f, hp + 0.0044f, 0.0901f), new Vector3(0.0062f, 0.0042f, 0.0060f), "White", false, 0.0008f);
            Box(val, "RearTieTail", new Vector3(0.0305f, hp + 0.0057f, 0.0803f), new Vector3(0.0048f, 0.0011f, 0.0163f), "White", false, 0.0003f).transform.localRotation = Quaternion.LookRotation(new Vector3(-0.0027f, -0.0008f, -0.0163f), Vector3.up);   // хвост лежит поверх кромки за жёлобом и заходит за неё на 4 мм
            // ---- откидная крышка тракта: шарнир сверху у заднего блока
            var lid = Node("validator_lid", val, new Vector3(0, hy, hz - RB - 0.0015f));
            var lc = lid.GetComponent<AdmComponent>();
            lc.motion = MotionKind.Hinge; lc.axis = Vector3.right; lc.amount = 40f;   // передний край с рукояткой поднимается вверх (угол по замечанию заказчика: 72° было много)
            var lt = lid.transform; float ll = L - RB - 0.003f, lz = -ll / 2f;
            // Вид сверху (фото заказчика 21.12): у шарнира крышка сужается в «язык» ≈69 мм шириной и ≈25 мм длиной, по бокам
            // от него — неподвижные «плечи» заднего блока; прорези между ними и показывают, где ось. Основная часть — на всю ширину.
            // Видео 22.12 (2 с, вид сверху на задвинутую зону, кадр с повышенной яркостью) и фото 1: язык ≈68 мм шириной (≈60 % ширины
            // корпуса между плечами), вдоль ≈63 мм: передние ≈31 мм — заподлицо с верхом крышки, задние ≈32 мм у шарнира — углубление
            // ≈6 мм, разделённое тремя тонкими рёбрами на 4 ячейки; плечи по бокам — на всю длину языка. Ступени и прорезей на основной
            // части крышки нет (на рендере сборки 110 были 4 прорези посередине — убраны).
            const float TW = 0.0748f, TL = 0.0688f, TR = 0.0205f, TS = 0.0400f, RD = 0.006f;   // фото 1 крупно (1,5 пикс/мм): углубление 20 мм, проём 23 мм. Прежде —   // видео 2 с: ячейки 28,5 мм, тёмная щель 10 мм, язык 30 мм
            float ml = ll - TL, mz = -(TL + ll) / 2f;
            {   // верх — один лист: основная часть и язычок без шва (на всех кадрах сплошной)
                float lx1 = WL / 2f, lx2 = TW / 2f, lz0 = -ll - ValExt - ValUnder, lz1 = -TL, lz2 = -TS;
                MeshObj(lt, "LidTop", AdmMeshKit.Plate("val_lid_top192", new[] { new Vector2(-lx1, lz0), new Vector2(lx1, lz0), new Vector2(lx1, lz1), new Vector2(lx2, lz1), new Vector2(lx2, lz2), new Vector2(-lx2, lz2), new Vector2(-lx2, lz1), new Vector2(-lx1, lz1) }, 0.0030f, 'y'), new Vector3(0, -0.0015f, 0), Quaternion.identity, "ValidatorBlack", true);
            }
            Box(lt, "LidTongueBody", new Vector3(0, -0.0135f, -(TS + TL) / 2f), new Vector3(TW, 0.024f, TL - TS), "ValidatorBlack", false, 0.0012f);
            Box(lt, "LidTongueRear", new Vector3(0, -0.0145f, -TS + 0.0003f), new Vector3(TW - 0.0006f, 0.0215f, 0.0008f), "ShelfBlack", false, 0f);   // торец язычка в щели тёмный (видео 14,5 с)
            {   // за язычком крышки — жёлоб: задняя стенка, от неё три треугольных косынки, ровное дно в 28 мм от верха крышки, перед ним тёмная щель с гребёнкой. Глубины —
                // по шести ракурсам вместе (фото 1, видео 2; 4,5; 6,5; 11 и 14,5 с)
                Vector3 V(float x, float y, float z) => new Vector3(x, hy + y, hz - RB - 0.0015f + z);
                // Видео 4,5; 6,5; 11; 14,5 с и фото с выдвинутыми зонами вместе: жёлоб — отдельная вставка 71,5 мм между плечами, по бокам тёмные щели ≈2 мм. Дно у стенки скруглено,
                // три ребра идут по всей высоте стенки и сходят клином на дно в 9 мм от неё
                const float CW = 0.0715f, CX = 0.0003f;
                Vector2[] cf = { new Vector2(-0.0009f, -0.0236f), new Vector2(-0.0014f, -0.0255f), new Vector2(-0.0026f, -0.0269f), new Vector2(-0.0044f, -0.0277f), new Vector2(-0.0070f, -0.0281f), new Vector2(-0.0150f, -0.0286f), new Vector2(-0.0268f, -0.0286f) };
                var cp = new List<Vector2>(cf); for (int i = cf.Length - 1; i >= 0; i--) cp.Add(cf[i] + new Vector2(i == 0 ? 0.0006f : 0f, -0.0016f));
                MeshObj(val, "ChuteSlope", AdmMeshKit.Plate("val_chute_floor192", cp.ToArray(), CW, 'x'), V(CX, 0, 0), Quaternion.identity, "PlasticSlate", true);
                Box(val, "ChuteFrontEdge", V(CX, -0.0322f, -0.0266f), new Vector3(CW, 0.0052f, 0.0010f), "PlasticSlate", false, 0f);
                foreach (float cs in new[] { -1f, 1f }) Box(val, "ChuteLip", V(CX + cs * (CW / 2f - 0.0005f), -0.0276f, -0.0140f), new Vector3(0.0010f, 0.0028f, 0.0252f), "PlasticSlate", false, 0f);
                foreach (float cs in new[] { -1f, 1f }) Box(val, "ChuteSideDark", V(cs * (TW / 2f + 0.0008f), -0.0162f, -0.0205f), new Vector3(0.0004f, 0.0290f, 0.0400f), "PcbBlack", false, 0f);
                Box(val, "ChuteUnder", V(0, -0.0352f, -0.0135f), new Vector3(TW + 0.0014f, 0.0008f, 0.0280f), "Void", false, 0f);
                Cyl(val, "ChuteNotch", V(0.0274f, -0.0282f, -0.0248f), new Vector3(0.0070f, 0.0012f, 0.0070f), "Void");
                Box(val, "ChuteBack", V(CX, -0.0159f, 0.0003f), new Vector3(CW, 0.0270f, 0.0028f), "PcbBlack", false, 0f);
                Box(val, "ChuteBackEdge", V(0, -0.0022f, 0.0009f), new Vector3(TW - 0.0010f, 0.0006f, 0.0014f), "FoldGlint", false, 0f);   // светлая кромка поперёк за жёлобом (все кадры)
                {   // ребро: клин и по толщине — 2 мм у стенки, 0,8 мм на носке
                    Vector2[] rp = { new Vector2(-0.0008f, -0.0040f), new Vector2(-0.0020f, -0.0048f), new Vector2(-0.0024f, -0.0130f), new Vector2(-0.0031f, -0.0190f), new Vector2(-0.0045f, -0.0226f), new Vector2(-0.0104f, -0.0279f), new Vector2(-0.0104f, -0.0290f), new Vector2(-0.0008f, -0.0290f) };
                    var rv = new List<float>(); var rn = new List<float>(); var rti = new List<int>(); float Th(Vector2 q) => Mathf.Lerp(0.0010f, 0.0004f, Mathf.InverseLerp(-0.0008f, -0.0104f, q.x));
                    void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 dir)
                    {
                        var nn = Vector3.Cross(p1 - p0, p2 - p0).normalized; if (Vector3.Dot(nn, dir) < 0) { (p1, p2) = (p2, p1); nn = -nn; }
                        foreach (var q in new[] { p0, p1, p2 }) { rti.Add(rv.Count / 3); rv.AddRange(new[] { q.x * 1000f, q.y * 1000f, q.z * 1000f }); rn.AddRange(new[] { nn.x, nn.y, nn.z }); }
                    }
                    Vector3 RP(Vector2 q, float sd) => new Vector3(sd * Th(q), q.y, q.x);
                    int rl = rp.Length - 1;
                    foreach (float sd in new[] { -1f, 1f }) for (int i = 0; i < rl - 1; i++) Tri(RP(rp[rl], sd), RP(rp[i], sd), RP(rp[i + 1], sd), Vector3.right * sd);
                    for (int i = 0; i < rl - 1; i++) { var ro = new Vector3(0, 0.3f, -1f); Tri(RP(rp[i], -1), RP(rp[i], 1), RP(rp[i + 1], 1), ro); Tri(RP(rp[i], -1), RP(rp[i + 1], 1), RP(rp[i + 1], -1), ro); }
                    var rib = AdmMeshKit.Data("val_chute_rib194", rv.ToArray(), rn.ToArray(), rti.ToArray());
                    for (int k = -1; k <= 1; k++) MeshObj(val, "ChuteRib", rib, V(0.0002f + k * 0.0207f, 0, 0), Quaternion.identity, "PcbBlack", false);
                }
                Box(val, "ChuteDark", V(0, -0.0236f, -0.0359f), new Vector3(TW, 0.0006f, 0.0092f), "Void", false, 0f);   // щель перед язычком крышки — сплошная чернота (фото 1, видео 14,5 с)
                Box(val, "ChuteFloor", V(0, -0.0540f, -0.0340f), new Vector3(TW, 0.0010f, 0.0240f), "Void", false, 0f);
                Box(val, "ChuteFront", V(0, -0.0390f, -TS - 0.0008f), new Vector3(TW, 0.0300f, 0.0010f), "PcbBlack", false, 0f);
                foreach (var (ca, cb) in new[] { (-0.0372f, -0.0202f), (-0.0185f, -0.0112f), (-0.0098f, -0.0025f), (-0.0010f, 0.0070f), (0.0080f, 0.0154f), (0.0163f, 0.0258f) })
                    Box(val, "ChuteComb", V((ca + cb) / 2f, -0.0302f, -0.0306f), new Vector3(cb - ca, 0.0030f, 0.0034f), "PlasticGloss", false, 0.0008f);   // в глубине щели, не выше дна жёлоба
                MeshObj(val, "ChuteHarness", AdmMeshKit.Tube("val_gap_harness146", new[] { V(0.0279f, -0.0300f, -0.0250f), V(0.0286f, -0.0220f, -0.0305f), V(0.0286f, -0.0240f, -0.0365f), V(0.0276f, -0.0400f, -0.0425f) }, 0.0032f, 8, 5), Vector3.zero, Quaternion.identity, "Cloth", false);
            }
            // знак — две глянцевые вставки 42×25 мм, обведены по фото 2 (сверху почти отвесно); остриём к панели
            foreach (var (nmV, pV) in new[] { ("a", Mm(-20.1f, -173.7f, 1.1f, -195.4f, 1.4f, -196.4f, -0.6f, -199.1f, -11.9f, -199.1f, -19.9f, -191.0f)), ("b", Mm(22.3f, -173.7f, 22.1f, -191.0f, 14.1f, -199.1f, 0.9f, -199.1f)) })
                MeshObj(lt, "LidLogo", AdmMeshKit.Plate("val_logo135" + nmV, pV, 0.0004f, 'y'), new Vector3(-0.0005f, 0.0002f, 0.0018f), Quaternion.identity, "PlasticGloss", false).transform.localScale = new Vector3(1.035f, 1f, 1f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(lt, "LidSide", new Vector3(sx * (WL / 2f - t / 2f), -0.0135f, mz), new Vector3(t, 0.024f, ml - 0.004f), "ValidatorBlack", true, 0.0015f);
                // неподвижные плечи заднего блока по бокам от языка (прорезь 1,5 мм)
                float sh0 = TW / 2f + 0.0010f, sh1 = W / 2f - 0.0042f, shw = sh1 - sh0;   // плечо 23 мм, снаружи остаётся узкая кромка стенки ≈4 мм (фото 1)
                Box(val, "RearShoulder", new Vector3(sx * (sh0 + sh1) / 2f, hy - 0.0310f, hz - RB - 0.00095f - TL / 2f), new Vector3(shw, 0.0620f, TL + 0.0011f), "ValidatorBlack", true, 0.0012f);
                // боковые стенки нижней половины поднимаются до верха по обе стороны крышки (крышка ≈100 мм утоплена между ними,
                // корпус ≈120 мм — фото сверху)
                float sw = (W - WL) / 2f - 0.001f + (sx < 0f ? WX : 0f), sxo = sx * (W / 2f + (sx < 0f ? WX : 0f)), sxm = sxo - sx * sw / 2f, sz9 = -hz - ValExt - ValUnder, sz8 = hz - RB;
                // в верхней кромке боковины — вырез 8,7 мм со скошенными краями (каталог T-06767: 40,3…11,6 мм перед передним винтом; фото 2, v5_top_zones_full_out)
                const float nA = -0.1139f, nB = -0.1217f, nC = -0.1373f, nD = -0.1442f, nDp = 0.0087f;
                MeshObj(val, "SideSkin", AdmMeshKit.Plate("val_side_skin208" + (sx < 0f ? "l" : "r"), new[] { new Vector2(sz9, -hy), new Vector2(hz - 0.003f, -hy), new Vector2(hz - 0.003f, sj - 0.002f), new Vector2(sz8, sj - 0.002f), new Vector2(sz8, hy - 0.0004f), new Vector2(nA, hy - 0.0004f), new Vector2(nB, hy - nDp), new Vector2(nC, hy - nDp), new Vector2(nD, hy - 0.0004f), new Vector2(sz9, hy - 0.0004f) }, 0.0006f, 'x'), new Vector3(sxo + sx * 0.0003f, 0, 0), Quaternion.identity, "ValidatorBlack", false);   // бок корпуса — одна гладкая стенка без стыков (каталог T-06767)
                MeshObj(val, "SideHigh", AdmMeshKit.Plate("val_side_high198" + (sx < 0f ? "l" : "r"), new[] { new Vector2(sz9, sj), new Vector2(sz8, sj), new Vector2(sz8, hy), new Vector2(nA, hy), new Vector2(nB, hy - nDp), new Vector2(nC, hy - nDp), new Vector2(nD, hy), new Vector2(sz9, hy) }, sw, 'x'), new Vector3(sxm, 0, 0), Quaternion.identity, "ValidatorBlack", true);
                foreach (var (na, nb) in new[] { (nA, nB), (nD, nC) })   // скосы на всех кадрах тёмные
                {
                    float sgn = Mathf.Sign(nb - na);
                    MeshObj(val, "SideNotch", AdmMeshKit.Plate("val_side_notch198" + (na == nA ? "a" : "b"), new[] { new Vector2(na, hy + 0.0001f), new Vector2(nb, hy - nDp + 0.0001f), new Vector2(nb + sgn * 0.0003f, hy - nDp + 0.0001f), new Vector2(na + sgn * 0.0003f, hy + 0.0001f) }, 0.0086f, 'x'), new Vector3(sxm, 0, 0), Quaternion.identity, "ShelfBlack", false);
                }
                float gx = sx < 0f ? -0.0629f : 0.0612f;   // канавка вдоль боковины до самой панели, проходит и по дну выреза
                foreach (var (g0, g1, gy) in new[] { (nA, 0.0074f, hy), (nC, nB, hy - nDp), (sz9, nD, hy) })
                    Box(val, "SideGroove", new Vector3(gx, gy + 0.0002f, (g0 + g1) / 2f), new Vector3(0.0007f, 0.0003f, g1 - g0), "PlasticDark", false, 0f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(lt, "LidStepSlot", new Vector3(sx * (TW / 2f + (WL - TW) / 4f), 0.0003f, -TL - 0.0004f), new Vector3((WL - TW) / 2f + 0.001f, 0.0006f, 0.0043f), "ShelfBlack", false, 0f);
                Box(val, "LidSeam", new Vector3(sx * (WL / 2f + 0.0004f), hy - 0.0010f, (0.0074f - hz - ValExt - ValUnder) / 2f), new Vector3(0.0009f, 0.0004f, hz + 0.0074f + ValExt + ValUnder), "Void", false, 0f);
            }
            Box(lt, "LidFront", new Vector3(0, -0.012f, -ll + 0.002f), new Vector3(WL, 0.018f, 0.004f), "ValidatorBlack", false, 0.0015f);
            Box(lt, "LidUnderPanel", new Vector3(0, -0.0132f, -ll - (ValExt + ValUnder) / 2f), new Vector3(WL, 0.0256f, ValExt + ValUnder + 0.0014f), "ValidatorBlack", false, 0f);
            // верхняя сторона тракта (видна, когда крышка открыта)
            Box(lt, "TractUp", new Vector3(0, -0.0235f, lz - 0.01f), new Vector3(WL - 2 * t - 0.002f, 0.002f, ll - 0.05f), "PlasticDark", false, 0.0005f);
            foreach (float rz in new[] { -0.075f, -0.15f, -0.225f })
                foreach (float rx in new[] { -0.026f, 0.026f })
                    Cyl(lt, "RollerUp", new Vector3(rx, -0.025f, rz), new Vector3(0.011f, 0.007f, 0.011f), "Rubber", Quaternion.Euler(0, 0, 90));
            Box(lt, "CisBar", new Vector3(0, -0.025f, -ll + 0.04f), new Vector3(WL - 0.012f, 0.003f, 0.014f), "CisGlass", false, 0.0008f);
            Box(lt, "CisLight", new Vector3(0, -0.0267f, -ll + 0.04f), new Vector3(WL - 0.02f, 0.0006f, 0.0025f), "White", false, 0.0002f);
            foreach (float sx in new[] { -0.036f, 0.036f })
                foreach (float sz in new[] { -ll + 0.016f, -0.045f })
                    Box(lt, "SensorUp", new Vector3(sx, -0.0247f, sz), new Vector3(0.007f, 0.0015f, 0.007f), "White", false, 0.0005f);
            // ---- задняя панель — узел «Задняя крышка валидатора»
            var rc = Node("validator_rear_cover", val, new Vector3(0, 0, hz + 0.0015f));
            var rt = rc.transform;
            Box(rt, "Cover", new Vector3(0.0015f, -0.0032f, 0), new Vector3(0.1210f, 0.0735f, 0.003f), "ValidatorBlack", true, 0.0015f);   // верх под плитой: над ней ничего не торчит (видео 2 с)
            Decal(rt, "Label", new Vector3(0.0015f, -0.0062f, 0.0016f), new Vector2(0.1210f, 0.0576f), "T_ValRear", Quaternion.Euler(0, 180, 0));
            foreach (var sp in new[] { new Vector2(-0.052f, 0.0185f), new Vector2(0.052f, 0.0185f), new Vector2(-0.052f, -0.031f), new Vector2(0.052f, -0.031f) })
                Cyl(rt, "Screw", new Vector3(sp.x, sp.y, 0.0022f), new Vector3(0.0055f, 0.0008f, 0.0055f), "Zinc", Quaternion.Euler(90, 0, 0));
            // разъём 2×5 и USB-B — под табличкой
            Box(rt, "Conn2x5", new Vector3(-0.012f, -0.022f, 0.004f), new Vector3(0.02f, 0.009f, 0.006f), "PlasticBlack", false, 0.0006f);
            for (int i = 0; i < 5; i++) for (int j = 0; j < 2; j++)
                    Box(rt, "Pin", new Vector3(-0.0195f + i * 0.0038f, -0.0242f + j * 0.0044f, 0.0071f), new Vector3(0.0022f, 0.0022f, 0.0004f), "PlasticBlack", false);
            Box(rt, "UsbB", new Vector3(0.014f, -0.022f, 0.0035f), new Vector3(0.012f, 0.011f, 0.005f), "Zinc", false, 0.0006f);
            Box(rt, "UsbBInsert", new Vector3(0.014f, -0.0215f, 0.0061f), new Vector3(0.008f, 0.0065f, 0.0004f), "PlasticBlack", false);
            return lt;
        }

        /// <summary>
        /// Кабель-цепь по фото и видео головы без крышки (коллега заказчика, 22.12): лежит плашмя широкой буквой U,
        /// пластины звеньев горизонтальны (сверху видны круглые оси и окошко с надписью), шаг ≈34,5 мм, ширина сверху ≈23 мм.
        /// x1/zA — неподвижная ветвь и шарнир её концевика (концевик загнут вниз, жгут уходит вниз к перегородке),
        /// x2/zB — подвижная ветвь и шарнир её концевика при задвинутой зоне (концевик на кронштейне зоны),
        /// apex — передний край оси петли при задвинутой зоне (петля у задней стенки). Длина цепи — из этого положения.
        /// </summary>
        static Vector2[] Mm(params float[] v) { var r = new Vector2[v.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(v[2 * i], v[2 * i + 1]) * 0.001f; return r; }

        static void BuildChain(string name, Transform drawer, float x1, float x2, float zA, float zB, float loopR, float y, float hx, float hz, bool moveOnWall)
        {
            // обе цепи на фото сверху 21.12 и видео 2 с — по 14 звеньев, шаг 36,9 (в масштабе начинки; настоящий ≈35 мм)
            const int n = 14; const float P = 0.0369f, Wp = 0.023f, Tc = 0.0355f, Le = 0.035f, L = n * P;
            var g = Group(_root, name);
            // звенья собираем и сливаем по материалам, одинаковые — копии. Какие жилы видны в проёме у каждого шарнира — по фото 1 и видео 11 и 14,5 с, в остальных проёмах темно
            int[] cores = moveOnWall ? new[] { 0, 0, 0, 0, 6, 5, 5, 0, 0, 0, 0, 0, 0, 0 } : new[] { 0, 0, 0, 0, 1, 2, 3, 4, 0, 0, 0, 0, 0, 0 };
            var made = new Dictionary<int, GameObject>();
            for (int i = 0; i < n; i++)
            {
                if (made.TryGetValue(cores[i], out var same)) { UnityEngine.Object.Instantiate(same, g).name = "Link" + i; continue; }
                var proto = Group(g, "Link" + i); made[cores[i]] = proto.gameObject;
                BuildChainLink(proto, P, Wp, Tc, cores[i]);
                CombineByMaterial(proto, name + "_link" + cores[i]);
                for (int k = proto.childCount - 1; k >= 0; k--)
                {
                    var c = proto.GetChild(k);
                    if (!c.name.StartsWith("Combined_")) UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
            }
            var ec = g.gameObject.AddComponent<EnergyChain>();
            ec.drawer = drawer; ec.x1 = x1; ec.x2 = x2; ec.zA = zA; ec.attachZ = zB - drawer.localPosition.z; ec.y = y;
            ec.length = L; ec.pitch = P; ec.loopR = loopR; ec.flip = moveOnWall;
            float y0 = SafeH;
            // неподвижный концевик: продолжает ветвь вперёд, на конце загнут вниз; жгут в оплётке — вниз к перегородке
            var fe = Group(_root, name + "_FixEnd");
            fe.localPosition = new Vector3(x1, y, zA - Le / 2f);
            BuildChainEnd(fe, Le, Wp, Tc, !moveOnWall);
            if (moveOnWall)
            {   // жгут сервисной цепи огибает снизу концевики и уходит в цепь валидатора
                // петля лежит поверх полки перегородки: два чёрных жгута, между ними слева полоска светлого провода (видео 13 с и 22 с, фото 1)
                float xl = -0.0468f, xr = x1, ze = zA - Le, yl0 = y - 0.02175f;
                // пучок из четырёх отдельных чёрных кабелей, а не два толстых шланга: на видео 2 с в петле видны их блики на −59, −55 и −50 мм
                int hk = 0;
                foreach (var (hl, hb, hrt, hy2, hr) in new[] { (-0.0118f, -0.0110f, 0.0084f, 0.0012f, 0.0030f), (-0.0066f, -0.0058f, 0.0034f, 0.0024f, 0.0029f), (-0.0016f, -0.0008f, -0.0014f, 0.0008f, 0.0027f), (0.0030f, 0.0040f, -0.0058f, 0.0020f, 0.0026f) })
                {
                    float hyy = yl0 + hy2, xm = (xl + xr) / 2f;
                    MeshObj(_root, name + "_HarnessFix", AdmMeshKit.Tube("chain_loop176_" + hk++, new[] {
                        new Vector3(xl + hl * 0.45f, y - 0.004f, zA + 0.0060f), new Vector3(xl + hl, hyy, zA - 0.0120f), new Vector3(xl + hl + 0.0012f, hyy, ze + 0.0080f), new Vector3(xm - 0.0095f + hl * 0.35f, hyy, ze + hb + 0.0024f), new Vector3(xm, hyy, ze + hb),
                        new Vector3(xm + 0.0080f + hrt * 0.45f, hyy, ze + hb + 0.0026f), new Vector3(xr + hrt - 0.0012f, hyy, ze + 0.0080f), new Vector3(xr + hrt, hyy, zA - 0.0120f), new Vector3(xr + hrt * 0.45f, y - 0.004f, zA + 0.0060f) }, hr, 10, 7), Vector3.zero, Quaternion.identity, "Cloth", false);
                }
                // в петле между жгутами серпом выглядывают жёлтый и белый провода (видео 4,5; 6,5; 11 и 14,5 с — четыре ракурса): концы уходят в толщу
                // чёрных жгутов, снаружи обрезов нет (скрин заказчика 26.12)
                var lw = new[] { new Vector4(-0.0551f, 0.0616f, -0.0930f, 0f), new Vector4(-0.0546f, 0.0617f, -0.0985f, 0f), new Vector4(-0.0522f, 0.0622f, -0.1040f, 0.3f), new Vector4(-0.0478f, 0.0637f, -0.1084f, 0.8f), new Vector4(-0.0412f, 0.0648f, -0.1106f, 1f),
                    new Vector4(-0.0351f, 0.0650f, -0.1112f, 1f), new Vector4(-0.0294f, 0.0648f, -0.1106f, 1f), new Vector4(-0.0240f, 0.0637f, -0.1090f, 0.8f), new Vector4(-0.0192f, 0.0622f, -0.1048f, 0.3f), new Vector4(-0.0164f, 0.0617f, -0.0990f, 0f), new Vector4(-0.0158f, 0.0616f, -0.0930f, 0f) };
                foreach (var (wn, wm, wz, wh, wr) in new[] { ("a", "WireYellow", -0.0010f, 0f, 0.0011f), ("b", "White", 0.0012f, 0.0006f, 0.0010f) })
                    MeshObj(_root, name + "_LoopWire", AdmMeshKit.Tube("chain_loop213w" + wn, System.Array.ConvertAll(lw, q => new Vector3(q.x, y0 + q.y + wh * q.w, q.z + wz * q.w)), wr, 8, 6), Vector3.zero, Quaternion.identity, wm, false);
            }
            // подвижный концевик — на зоне: продолжает ветвь вперёд; под ним кронштейн, жгут в оплётке — вниз в зону
            float dx = x2 - drawer.localPosition.x, dz = zB - drawer.localPosition.z, yl = y - y0;
            var me = Group(drawer, name + "_MoveEnd");
            me.localPosition = new Vector3(dx, yl, dz - Le / 2f);
            BuildChainEnd(me, Le, Wp, Tc, moveOnWall);
            float sx = Mathf.Sign(x2 - x1);                       // наружу от петли
            if (moveOnWall)
            {
                // концевик держит короб из чёрного листа, открытый сверху: правая стенка вдоль концевика и передняя поперёк, верх обеих в 97,5 мм от дна (фото 1 крупно,
                // видео 2; 6,5 и 11 с). Стоит на загнутом верхе правой боковины; внизу передней стенки узкая прорезь
                Vector3 B(float x, float h, float z) => new Vector3((x - 121.5f) * 0.001f, h * 0.001f, z * 0.001f);
                Box(drawer, name + "_BoxSide", B(165.0f, 82.4f, -22.0f), new Vector3(0.0012f, 0.0302f, 0.0560f), "ShelfBlack", false, 0f);
                Box(drawer, name + "_BoxSideEdge", B(165.0f, 97.6f, -25.0f), new Vector3(0.0007f, 0.0005f, 0.0500f), "FoldGlint", false, 0f);
                Box(drawer, name + "_BoxFront", B(155.3f, 82.4f, -49.8f), new Vector3(0.0194f, 0.0302f, 0.0012f), "HammerDark", false, 0f);
                Box(drawer, name + "_BoxFrontEdge", B(155.3f, 97.6f, -49.8f), new Vector3(0.0200f, 0.0005f, 0.0007f), "FoldGlint", false, 0f);
                Box(drawer, name + "_BoxSlit", B(159.4f, 72.5f, -49.1f), new Vector3(0.0011f, 0.0104f, 0.0003f), "Void", false, 0f);
                Box(drawer, name + "_BoxLeft", B(145.9f, 82.4f, -46.0f), new Vector3(0.0012f, 0.0302f, 0.0076f), "ShelfBlack", false, 0f);
                Box(drawer, name + "_BoxLeftEdge", B(145.9f, 97.6f, -46.0f), new Vector3(0.0007f, 0.0005f, 0.0076f), "FoldGlint", false, 0f);
                // второй чёрный жгут: из концевика вперёд внутрь короба и вниз (видео 2 и 11 с), первый огибает плиту датчиков
                MeshObj(drawer, name + "_Harness2", AdmMeshKit.Tube("chain_val_h177", new[] { B(153.5f, 88f, 8f), B(155.0f, 87f, -9f), B(156.8f, 82f, -23f), B(157.0f, 76f, -34f), B(156.8f, 72.5f, -42f), B(156.6f, 71.5f, -49.6f) }, 0.0027f, 10, 6), Vector3.zero, Quaternion.identity, "Cloth", false);
                Box(drawer, name + "_BoxBottom", B(155.4f, 66.9f, -22.0f), new Vector3(0.0190f, 0.0010f, 0.0550f), "HammerDark", false, 0f);   // дно короба (фото 1 крупно: пола сквозь него не видно)
            }
            else
            {
                // стойка от дна зоны до концевика
                Box(drawer, name + "_Post", new Vector3(dx + sx * (Wp / 2f - 0.002f), (0.0065f + yl - Tc / 2f) / 2f, dz - Le / 2f), new Vector3(0.002f, yl - Tc / 2f - 0.0065f, 0.022f), "HeadInside", false, 0.0005f);
                Box(drawer, name + "_PostTab", new Vector3(dx, yl - Tc / 2f - 0.001f, dz - Le / 2f), new Vector3(Wp, 0.002f, 0.022f), "HeadInside", false, 0.0005f);
            }
            if (moveOnWall) { ec.Refresh(); return; }   // у цепи валидатора жгутов два: RearHarness и Harness2, третьего ни на одном кадре нет
            // жгут выходит из самого концевика (начинается внутри звена, между пластинами), загибается вниз и заканчивается
            // разъёмом: у сервисной зоны — на левой кромке главной платы (ряд разъёмов XP), у валидатора — в правом боку валидатора
            float ho = moveOnWall ? 0.008f : -sx * 0.016f, ez = dz - Le;
            Vector3 hEnd; Vector3 plugSize;
            var vtr = moveOnWall ? drawer.Find("validator") : null;
            if (moveOnWall) { float vx = vtr != null ? vtr.localPosition.x + 0.0615f : dx + ho; hEnd = new Vector3(vx, 0.06f, ez - 0.05f); plugSize = new Vector3(0.006f, 0.014f, 0.02f); }
            else { hEnd = new Vector3(dx + ho, 0.026f, ez - 0.02f); plugSize = new Vector3(0.012f, 0.009f, 0.022f); }
            var hm = new[] { new Vector3(dx, yl, dz - Le * 0.5f), new Vector3(dx, yl - 0.001f, ez - 0.006f),
                new Vector3((dx + hEnd.x) / 2f, (yl + hEnd.y) / 2f + 0.004f, ez - 0.018f),
                new Vector3(hEnd.x, hEnd.y + 0.012f, hEnd.z + (moveOnWall ? 0.012f : 0.006f)), hEnd };
            if (!moveOnWall)
            {
                Vector3 H(float x, float h, float z) => new Vector3((x + 130f) * 0.001f, h * 0.001f, z * 0.001f);   // гофра: из цепи вниз вдоль стенки, под БП и вправо (фото 2 и видео 2 с)
                hm = new[] { new Vector3(dx + 0.0010f, yl - 0.0010f, 0.0640f), new Vector3(-0.0680f, yl - 0.0030f, 0.0400f), H(-206.0f, 80f, 15f), H(-208.1f, 80f, 0f), H(-209.4f, 77f, -14f), H(-208.8f, 71f, -29f), H(-206.0f, 63f, -45f), H(-200.5f, 53f, -58f), H(-192.5f, 41f, -69f), H(-180.0f, 28f, -79f),
                    H(-156.0f, 18f, -86f), H(-133.0f, 15f, -87.8f), H(-105.0f, 14.5f, -87.4f), H(-84.0f, 14.5f, -86f), H(-74.0f, 14.5f, -78f), H(-93f, 12.0f, -88.3f), H(-87f, 7f, -90.5f), H(-85.5f, 1.6f, -91.5f) };
                MeshObj(drawer, name + "_HarnessMove", AdmMeshKit.Tube(name + "_hm188", hm, 0.0078f, 14, 6), Vector3.zero, Quaternion.identity, "Braid", false);   // плетёная оплётка (фото 1 крупно)
                // белая стяжка притягивает гофру к высокому листу: лента 4,5 мм и замок 8×8 мм сверху
                {   // лента обхватывает гофру целиком: от листа поверх неё, вниз по другому боку и под ней обратно к листу; замок сидит на ленте сверху справа (фото 1 и 2)
                    const float hr = 0.0078f, bt = 0.0011f;
                    Vector2[] Band(float a0, float a1, float lead)
                    {   // разомкнутое кольцо вокруг нуля от угла a0 до a1 (по часовой), lead — прямые концы влево
                        var oa = new List<Vector2>(); var ia = new List<Vector2>();
                        for (int k = 0; k <= 20; k++) { float a = Mathf.Lerp(a0, a1, k / 20f) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); oa.Add(d * (hr + bt)); ia.Add(d * (hr - 0.0003f)); }
                        if (lead > 0f) { oa.Insert(0, new Vector2(-lead, oa[0].y - 0.0010f)); ia.Insert(0, new Vector2(-lead, oa[0].y - bt)); }   // нижний возврат ленты на фото 2 не виден — он спрятан за гофрой
                        ia.Reverse(); oa.AddRange(ia); return oa.ToArray();
                    }
                    var tc = H(-208.1f, 80.0f, -0.4f);
                    MeshObj(drawer, name + "_TieBand", AdmMeshKit.Plate("tie_band207", Band(118f, -118f, 0.0156f), 0.0046f, 'z'), tc, Quaternion.identity, "Capron", false);
                    Box(drawer, name + "_TieOuter", tc + new Vector3(-0.0166f, 0, 0), new Vector3(0.0011f, 0.0142f, 0.0046f), "Capron", false, 0.0003f);
                    var tilt = Quaternion.Euler(0, 0, -20f);   // замок лежит по касательной к гофре
                    Box(drawer, name + "_TieHead", tc + tilt * new Vector3(0, hr + 0.0021f, 0), new Vector3(0.0072f, 0.0042f, 0.0076f), "Capron", false, 0.0009f).transform.localRotation = tilt;
                    Box(drawer, name + "_TieEnd", tc + tilt * new Vector3(0.0046f, hr + 0.0026f, 0), new Vector3(0.0026f, 0.0011f, 0.0044f), "Capron", false, 0.0003f).transform.localRotation = tilt;
                    MeshObj(drawer, name + "_TieLow", AdmMeshKit.Plate("tie_low171", Band(268f, -88f, 0f), 0.0046f, 'x'), H(-111.4f, 14.7f, -87.5f), Quaternion.identity, "Capron", false);
                }
                ec.Refresh();
                return;
            }
            MeshObj(drawer, name + "_HarnessMove", AdmMeshKit.Tube(name + "_hm", hm, 0.0055f), Vector3.zero, Quaternion.identity, "Cloth", false);
            Box(drawer, name + "_HarnessPlug", hEnd + (moveOnWall ? new Vector3(-0.002f, 0, 0) : new Vector3(0, -0.003f, 0)), plugSize, "PlasticBlack", false, 0.001f);
            // белые стяжки на оплётке (фото 22.12)
            CableTie(drawer, name + "_TieMove", Vector3.Lerp(hm[2], hm[3], 0.5f), hm[3] - hm[2], 0.0055f);
            ec.Refresh();
        }

        /// <summary>Белая стяжка на жгуте радиуса r: кольцо-лента поперёк направления dir и «замок» сбоку.</summary>
        static void CableTie(Transform parent, string name, Vector3 pos, Vector3 dir, float r)
        {
            var g = Group(parent, name);
            g.localPosition = pos; g.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            MeshObj(g, "Band", AdmMeshKit.Torus(r + 0.0006f, 0.0009f), Vector3.zero, Quaternion.identity, "White", false);   // тор лежит в XY, ось — вдоль жгута
            Box(g, "Lock", new Vector3(r + 0.0018f, 0, 0), new Vector3(0.0035f, 0.0045f, 0.004f), "White", false, 0.0006f);
        }

        /// <summary>Звено (или концевик) цепи, лежащей плашмя: верхняя и нижняя пластины — полоса со скруглением вокруг оси
        /// переднего шарнира (диск), сверху круглая головка оси и окошко с надписью, по краям перемычки, внутри провода.
        /// kind: 0 — звено, 1 — неподвижный концевик (ось шарнира к первому звену — его), 2 — подвижный (ось — у последнего звена).
        /// Локально: Z — вдоль цепи (к следующему по ходу от неподвижного конца), Y — вверх.</summary>
        static readonly (float x, float z)[] ChainCut = { (-11.7f, 9.9f), (-8f, 10.9f), (-4.8f, 11.7f), (0f, 12.4f), (4.5f, 11.6f), (8.1f, 9.2f), (10.6f, 6.2f), (11.7f, 4.2f) };   // те же точки — в tools/art/make_head_details.py
        static void BuildChainLink(Transform l, float len, float Wp, float Tc, int kind)
        {
            // Фото сверху 21.12 крупно: у звена скруглённый конец с осью (+z), он лежит поверх начала следующего; рядом с соседом — ряд из двух
            // углублений (трапеция с вогнутыми боками и квадрат с точкой). Рисунок — T_ChainLink (23×33,3 мм), форма — пластины и скругления.
            // верхняя пластина доходит до оси соседа и вырезана вокруг его скруглённого конца: справа по дуге R12,4, слева прямее. Щель между ними 1 мм,
            // слева в ней виден клин нижней пластины (видео 2; 6,5; 11 и 14,5 с, выпрямленные кадры, 24.12)
            const float pt = 0.0025f, z0 = 0.0020f;
            float yT = Tc / 2f - pt / 2f, yL = yT - pt, h2 = len / 2f;
            var lp = new List<Vector2>();
            for (int k = 0; k <= 14; k++) { float a = Mathf.PI * k / 14f; lp.Add(new Vector2(0.0116f * Mathf.Cos(a), h2 + 0.0116f * Mathf.Sin(a))); }
            foreach (var (qx, qz) in ChainCut) lp.Add(new Vector2(Mathf.Clamp(qx, -11.6f, 11.6f) * 0.001f, qz * 0.001f - h2));
            MeshObj(l, "PlateUp", AdmMeshKit.Plate("chain_link_top168", lp.ToArray(), pt, 'y'), new Vector3(0, yT, 0), Quaternion.identity, "ChainGrey", false);
            Box(l, "PlateLow", new Vector3(0, yL, (z0 - h2) / 2f), new Vector3(Wp - 0.0010f, pt, h2 + z0), "ChainMid", false, 0f);
            Cyl(l, "PlateLowEnd", new Vector3(0, yL, -h2), new Vector3(Wp - 0.0010f, pt, Wp - 0.0010f), "ChainMid");
            Box(l, "PlateLow", new Vector3(0, -yL, (z0 - h2) / 2f), new Vector3(Wp - 0.0010f, pt, h2 + z0), "ChainGrey", false, 0f);
            Cyl(l, "PlateLowEnd", new Vector3(0, -yL, -h2), new Vector3(Wp - 0.0010f, pt, Wp - 0.0010f), "ChainGrey");
            Decal(l, "Top", new Vector3(0, Tc / 2f + 0.0003f, 0.0076f), new Vector2(0.0248f, 2f * h2 + 0.0092f), "T_ChainLink", Quaternion.Euler(90f, 0f, 0f), true);   // рисунок от +12,2 мм за осью до −15,45 мм
            // низ звена такой же, как верх: пластина со скруглённым концом и утопленная пластина под соседа
            MeshObj(l, "PlateDown", AdmMeshKit.Plate("chain_link_top168", lp.ToArray(), pt, 'y'), new Vector3(0, -yT, 0), Quaternion.identity, "ChainGrey", false);
            // боковины; между ними — перемычки. Внутренняя (со стороны петли) узкая, с табличкой «18X25»: между перемычками открытые проёмы, в них видны жилы
            // (v5_validator_pos_sensor_chains, v5_validator_sensor_latch_pedestal, фото 1)
            Box(l, "BarIn", new Vector3(-Wp / 2f + 0.0012f, -pt / 2f, -0.0009f), new Vector3(0.0024f, Tc - pt - 0.0002f, 0.0161f), "White", false, 0.0003f);
            Decal(l, "BarLabel", new Vector3(-Wp / 2f - 0.0001f, -0.0030f, -0.0018f), new Vector2(0.0074f, 0.0166f), "T_ChainLink", Quaternion.Euler(0, 90f, 0), true);
            // жилы лежат в проёме у шарнира: от своей перемычки до следующей. kind — какие из них видны (0 — только тёмные кабели)
            var cs = new List<(float x, float y, float r, int col)> { (-2.0f, 7.6f, 1.7f, 1), (-1.6f, 3.8f, 1.7f, 0), (-2.2f, -0.2f, 1.7f, 1), (-2.6f, -4.4f, 1.7f, 0), (-4.6f, -7.4f, 1.5f, 1) };
            if (kind == 1) cs.AddRange(new[] { (-4.4f, 8.6f, 0.9f, 5), (-4.2f, 5.8f, 0.8f, 4), (-5.2f, 1.4f, 0.8f, 4) });                                             // белая
            if (kind == 2) cs.AddRange(new[] { (-4.2f, 8.4f, 0.7f, 7), (-4.9f, 6.6f, 0.7f, 7), (-4.0f, 5.0f, 0.7f, 5), (-5.6f, 3.2f, 0.7f, 7), (-5.0f, 0.4f, 0.8f, 4) });   // жёлто-зелёные
            if (kind == 3) cs.AddRange(new[] { (-4.2f, 8.2f, 0.7f, 6), (-5.0f, 6.2f, 0.7f, 6), (-5.6f, 3.6f, 0.7f, 6), (-5.8f, 0.6f, 0.7f, 6) });                       // красные
            if (kind == 4) cs.AddRange(new[] { (-4.2f, 8.4f, 0.7f, 5), (-4.8f, 6.6f, 0.7f, 6), (-5.2f, 4.6f, 0.7f, 5), (-5.8f, 2.4f, 0.7f, 6), (-5.6f, -0.2f, 0.8f, 4) });   // красные с белыми
            if (kind == 5) cs.AddRange(new[] { (-4.2f, 8.4f, 0.7f, 8), (-4.8f, 6.8f, 0.7f, 8), (-5.2f, 5.0f, 0.7f, 7), (-5.8f, 3.0f, 0.7f, 9), (-6.0f, 0.8f, 0.7f, 7), (-5.4f, -1.6f, 0.7f, 5) });   // сиреневые, зелёная, оранжевая
            if (kind == 6) cs.AddRange(new[] { (-4.2f, 8.2f, 0.7f, 7), (-5.0f, 6.4f, 0.8f, 5), (-5.6f, 4.2f, 0.7f, 5), (-5.8f, 1.8f, 0.7f, 7) });                       // зелёные с белыми
            for (int wi = 0; wi < cs.Count; wi++)
            {
                var (wx, wy, wr, wcol) = cs[wi]; float wj = (wi % 2 == 0 ? 1f : -1f) * (wi < 5 ? 0.0002f : 0.0006f), za = -0.0060f, zb2 = h2 + 0.0125f;
                MeshObj(l, "Core" + wcol, AdmMeshKit.Tube("chain_core207_" + kind + "_" + wi, new[] { new Vector3(wx * 0.001f, wy * 0.001f, za), new Vector3(wx * 0.001f + wj, wy * 0.001f + wj * 0.8f, Mathf.Lerp(za, zb2, 0.35f)), new Vector3(wx * 0.001f - wj, wy * 0.001f - wj, Mathf.Lerp(za, zb2, 0.70f)), new Vector3(wx * 0.001f, wy * 0.001f, zb2) }, wr * 0.001f, 6, 2), Vector3.zero, Quaternion.identity, "White", false);
            }
            float bl = len - 0.0140f; float yA = Tc / 2f - 0.0115f, yB = -Tc / 2f + 0.0105f, y1 = Tc / 2f - 0.004f, y2 = -Tc / 2f + 0.002f;   // окно в боку — у шарнира, 9,5 мм на 13,5 мм (видео 6,5 и 11 с)
            foreach (float sx in new[] { 1f })   // наружная сторона петли
            {
                float bx = sx * (Wp / 2f - 0.0015f);
                Box(l, "Bar", new Vector3(bx, -0.001f, 0), new Vector3(0.003f, Tc - 0.006f, bl), "ChainDark", false, 0f);
                Box(l, "BarTop", new Vector3(bx - sx * 0.0004f, (yA + y1) / 2f, h2), new Vector3(0.0026f, y1 - yA, 0.0150f), "ChainDark", false, 0f);
                Box(l, "BarLow", new Vector3(bx - sx * 0.0004f, (yB + y2) / 2f, h2), new Vector3(0.0026f, yB - y2, 0.0150f), "ChainDark", false, 0f);
                Box(l, "WireBack", new Vector3(sx * (Wp / 2f - 0.0085f), (yA + yB) / 2f, h2), new Vector3(0.0020f, yA - yB, 0.0200f), "ChainDark", false, 0f);
                var wc = new[] { ("WirePink", 0.14f, -9f), ("White", 0.33f, 12f), ("Red", 0.50f, -6f), ("White", 0.68f, 10f), ("WireGrey", 0.86f, -7f) };
                foreach (var (wm, wt, wa) in wc) Box(l, "Wire", new Vector3(sx * (Wp / 2f - 0.0058f), yB + (yA - yB) * wt, h2), new Vector3(0.0014f, 0.0013f, 0.0190f), wm, false, 0f).transform.localRotation = Quaternion.Euler(wa, 0, 0);
            }
            foreach (var c in l.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            // всё звено — на одном материале: рисунок верха, табличка и цвета лежат в одной текстуре (было 9 материалов на каждое из 28 звеньев)
            const float aw = 38.8f, ah = 46.1f;
            foreach (var mf in l.GetComponentsInChildren<MeshFilter>(true))
            {
                string pn = mf.gameObject.name, mn = mf.GetComponent<MeshRenderer>().sharedMaterial.name;
                var am = UnityEngine.Object.Instantiate(mf.sharedMesh); var uv = am.uv; if (uv == null || uv.Length != am.vertexCount) uv = new Vector2[am.vertexCount];
                int cell = pn == "BarIn" ? 1 : pn.StartsWith("Core") ? int.Parse(pn.Substring(4)) : mn.EndsWith("ChainMid") ? 2 : mn.EndsWith("ChainDark") ? 3 : mn.EndsWith("ChainGrey") ? (pn == "PlateUp" ? 3 : 0) : mn.EndsWith("WireGrey") ? 4 : mn.EndsWith("Red") ? 6 : mn.EndsWith("Green") ? 7 : 5;
                for (int q = 0; q < uv.Length; q++)
                    uv[q] = pn == "Top" ? new Vector2(uv[q].x * 24.8f / aw, uv[q].y) : pn == "BarLabel" ? new Vector2((25.8f + 7.4f * uv[q].x) / aw, 1f - 16.6f / ah * (1f - uv[q].y)) : new Vector2(36.5f / aw, 1f - (cell * 4.4f + 2.2f) / ah);
                am.uv = uv; mf.sharedMesh = am; mf.GetComponent<MeshRenderer>().sharedMaterial = TexMat("T_ChainLink", true);
            }
        }

        /// <summary>Концевик цепи: +z — к цепи, шарнир на z = Le/2. round — со скруглённой головой и хвостом (сервисная: неподвижный, валидатор: на зоне),
        /// иначе пластинка с рамкой под скруглённым концом последнего звена. Оба сужаются к внутренней стороне петли (фото сверху 21.12).</summary>
        static void BuildChainEnd(Transform l, float Le, float Wp, float Tc, bool round)
        {
            const float pt = 0.0025f; float yT = Tc / 2f - pt / 2f, yL = yT - pt, z0 = Le / 2f;
            // контуры (x, z) в мм от шарнира
            var pts = round
                ? new[] { new Vector2(11.8f, 0f), new Vector2(11.8f, -35.3f), new Vector2(2.4f, -35.3f), new Vector2(0.4f, -33.6f), new Vector2(-3.8f, -11.8f), new Vector2(-4.4f, -8f), new Vector2(-4.4f, 0f) }
                : new[] { new Vector2(-11.7f, -5.4f), new Vector2(-9f, -9.2f), new Vector2(-5f, -11.9f), new Vector2(0f, -12.9f), new Vector2(4f, -12.3f), new Vector2(6f, -11.4f), new Vector2(2.8f, -31.3f), new Vector2(1.6f, -33.9f), new Vector2(-0.3f, -35.2f), new Vector2(-11.7f, -35.2f) };
            var xz = System.Array.ConvertAll(pts, q => new Vector2(q.x * 0.001f, z0 + q.y * 0.001f));
            string key = round ? "chain_end_r168" : "chain_end_f168";   // контуры сняты с выпрямленных кадров: лапка на 4 мм длиннее и шире у шейки, пластинка сужается меньше, её верх — по дуге вокруг звена
            MeshObj(l, "EndPlate", AdmMeshKit.Plate(key, xz, pt, 'y'), new Vector3(0, yT, 0), Quaternion.identity, "ChainGrey", false);
            MeshObj(l, "EndBody", AdmMeshKit.Plate(key + "b", xz, Tc - pt - 0.001f, 'y'), new Vector3(0, -pt / 2f, 0), Quaternion.identity, "ChainDark", false);
            if (round)
            {
                Cyl(l, "EndHead", new Vector3(0, yT, z0), new Vector3(0.0244f, pt, 0.0244f), "ChainGrey");
                Cyl(l, "EndHeadLow", new Vector3(0, -pt / 2f, z0), new Vector3(Wp - 0.0014f, Tc - pt - 0.001f, Wp - 0.0014f), "ChainDark");
                Decal(l, "Top", new Vector3(0, Tc / 2f + 0.0003f, z0 - 0.0116f), new Vector2(0.0248f, 0.0484f), "T_ChainEndR", Quaternion.Euler(90f, 0f, 0f), true);
            }
            else
            {
                Box(l, "EndLow", new Vector3(0, yL, z0 - 0.003f), new Vector3(Wp - 0.0010f, pt, 0.0200f), "ChainMid", false, 0.0003f);
                Decal(l, "Top", new Vector3(0, Tc / 2f + 0.0003f, z0 - 0.0203f), new Vector2(0.0248f, 0.0306f), "T_ChainEndF", Quaternion.Euler(90f, 0f, 0f), true);
            }
            foreach (var c in l.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        }

        /// <summary>Кабели клиента: 220 В от ввода в нише правого борта к розетке за АДМ, витая пара — к сетевой розетке.</summary>
        /// <summary>
        /// Плотная траектория кабеля по Catmull-Rom (16 точек на участок) с ограничением снизу: кабель лежит НА плитке,
        /// сплайн не «проваливается» под пол на спуске (низ кабеля ≥ 1 мм над полом y = 0).
        /// </summary>
        static Vector3[] OnFloor(Vector3[] p, float radius)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int k = 0; k < 16; k++)
                {
                    float t = k / 16f, t2 = t * t, t3 = t2 * t;
                    var q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    q.y = Mathf.Max(q.y, radius + 0.001f);
                    o.Add(q);
                }
            }
            var last = p[p.Length - 1]; last.y = Mathf.Max(last.y, radius + 0.001f); o.Add(last);
            return o.ToArray();
        }

        static Transform _cablesGroup;

        /// <summary>Кабель MagicBox → терминал одним куском, как в каталоге ЗИП (T-06039, рядом линейка) и на видео 22.12 (11 с): гладкий Ø5 мм из ввода,
        /// пружина виток к витку Ø14,6 мм длиной 20 см (35 витков, навивка левая), гладкий конец и ребристый хвостовик 8×7 мм у терминала.
        /// Огрызок шнура, запечённый в модель терминала, вырезан из самой модели (tools/models/cut_terminal_cord.py).</summary>
        static void BuildTerminalCord(GameObject model, Transform term)
        {
            if (_cablesGroup == null) return;
            float top = LidTop; const float wr = 0.0025f, hr = 0.0048f; const int turns = 35, perTurn = 18;
            var g = Group(_cablesGroup, "TerminalCable");
            Vector3 T(float x, float h, float z) => new Vector3(x, top + h, z);
            Vector3[] Pts(params float[] v) { var o = new Vector3[v.Length / 3]; for (int k = 0; k < o.Length; k++) o[k] = T(v[3 * k], v[3 * k + 1], v[3 * k + 2]); return o; }
            // ось пружины: от ввода в пазу вперёд и вверх, через кромку крышки и по крышке назад вдоль терминала
            var axis = Smooth(new[] { T(0.2187f, -0.0310f, 0.0470f), T(0.2183f, -0.0180f, 0.0260f), T(0.2110f, -0.0025f, 0.0115f), T(0.2045f, 0.0045f, 0.0080f), T(0.1965f, 0.0088f, 0.0110f), T(0.1870f, 0.0082f, 0.0220f),
                T(0.1800f, 0.0074f, 0.0400f), T(0.1760f, 0.0074f, 0.0640f), T(0.1725f, 0.0074f, 0.0900f), T(0.1705f, 0.0074f, 0.1130f), T(0.1700f, 0.0074f, 0.1360f) }, 60);
            int n = turns * perTurn; var P = Resample(axis, n);
            var coil = new Vector3[n + 1]; var nrm = new Vector3(0.25f, 1f, 0f);
            for (int k = n; k >= 0; k--)
            {
                var tan = (P[Mathf.Min(k + 1, n)] - P[Mathf.Max(k - 1, 0)]).normalized;
                nrm = Vector3.ProjectOnPlane(nrm, tan).normalized; var bin = Vector3.Cross(tan, nrm);
                float th = 2f * Mathf.PI * (k - n) / perTurn;
                coil[k] = P[k] + hr * (Mathf.Cos(th) * nrm + Mathf.Sin(th) * bin);
            }
            // гладкие концы — форма упругого шнура, лежащего на крышке (посчитана отдельно: минимум изгиба, наименьший радиус 11–14 мм)
            var path = new List<Vector3>();
            var a0 = Smooth(Pts(0.2187f, -0.0310f, 0.0718f, 0.2187f, -0.0307f, 0.0697f, 0.2186f, -0.0301f, 0.0676f, 0.2186f, -0.0294f, 0.0656f, 0.2187f, -0.0286f, 0.0636f, 0.2189f, -0.0277f, 0.0616f, 0.2191f, -0.0270f, 0.0596f, 0.2195f, -0.0265f, 0.0576f, 0.2200f, -0.0263f, 0.0555f, 0.2207f, -0.0264f, 0.0535f, 0.2214f, -0.0269f, 0.0516f, 0.2221f, -0.0277f, 0.0498f, coil[0].x, coil[0].y - top, coil[0].z), 3);
            for (int k = 0; k < a0.Length - 1; k++) path.Add(a0[k]);
            path.AddRange(coil);
            var a1 = Smooth(Pts(coil[n].x, coil[n].y - top, coil[n].z, 0.1676f, 0.0099f, 0.1376f, 0.1650f, 0.0068f, 0.1398f, 0.1627f, 0.0042f, 0.1428f, 0.1607f, 0.0028f, 0.1465f, 0.1590f, 0.0026f, 0.1507f, 0.1574f, 0.0027f, 0.1549f, 0.1558f, 0.0027f, 0.1592f, 0.1541f, 0.0027f, 0.1634f, 0.1521f, 0.0027f, 0.1675f, 0.1498f, 0.0027f, 0.1713f, 0.1469f, 0.0027f, 0.1748f, 0.1435f, 0.0027f, 0.1777f, 0.1395f, 0.0027f, 0.1798f, 0.1352f, 0.0027f, 0.1809f, 0.1307f, 0.0027f, 0.1809f, 0.1264f, 0.0027f, 0.1797f, 0.1226f, 0.0027f, 0.1774f, 0.1195f, 0.0026f, 0.1742f, 0.1172f, 0.0027f, 0.1703f, 0.1158f, 0.0038f, 0.1663f, 0.1153f, 0.0060f, 0.1623f, 0.1154f, 0.0083f, 0.1583f), 3);
            for (int k = 1; k < a1.Length; k++) path.Add(a1[k]);
            MeshObj(g, "Cord", AdmMeshKit.Tube("term_cord152", path.ToArray(), wr, 10, 1), Vector3.zero, Quaternion.identity, "PlasticBlack", false);
            // хвостовик у терминала: место ввода берём из самой модели — вершина, которой закрыт вырез от прежнего шнура
            Vector3 cap = T(0.1191f, 0.0142f, 0.1322f), best = cap; float bd = 1f;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                foreach (var v in mf.sharedMesh.vertices) { var q = _root.InverseTransformPoint(mf.transform.TransformPoint(v)); float dd = (q - cap).sqrMagnitude; if (dd < bd) { bd = dd; best = q; } }
            var end = path[path.Count - 1]; var dir = (end - cap).normalized; var rot = Quaternion.LookRotation(dir, Vector3.up);
            MeshObj(g, "BootCore", AdmMeshKit.Tube("term_boot_core152", new[] { cap - dir * 0.003f, cap + dir * 0.012f, end }, 0.0031f), Vector3.zero, Quaternion.identity, "PlasticBlack", false);
            for (int k = 0; k < 5; k++)
                Box(g, "BootRib", cap + dir * (0.0030f + 0.0053f * k), new Vector3(0.0080f, 0.0072f, 0.0044f), "PlasticBlack", false, 0.0012f).transform.localRotation = rot;
            _termJoin = $"цельный шнур, точек {path.Count}, пружина {turns} витков; ближайшая вершина модели к вводу {Mathf.Sqrt(bd) * 1000f:0.0} мм";
        }
        public static string _termJoin = "";

        static Vector3[] Smooth(Vector3[] p, int per)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int k = 0; k < per; k++) { float t = k / (float)per, t2 = t * t, t3 = t2 * t; o.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)); }
            }
            o.Add(p[p.Length - 1]); return o.ToArray();
        }

        /// <summary>n + 1 точек через равные отрезки длины.</summary>
        static Vector3[] Resample(Vector3[] p, int n)
        {
            var len = new float[p.Length]; for (int i = 1; i < p.Length; i++) len[i] = len[i - 1] + (p[i] - p[i - 1]).magnitude;
            var o = new Vector3[n + 1]; int j = 0;
            for (int k = 0; k <= n; k++)
            {
                float d = len[p.Length - 1] * k / n; while (j < p.Length - 2 && len[j + 1] < d) j++;
                o[k] = Vector3.Lerp(p[j], p[j + 1], (d - len[j]) / Mathf.Max(len[j + 1] - len[j], 1e-7f));
            }
            return o;
        }

        static void BuildCables(float hw, float y0, float iecZ, float rjZ, float iecX, float iecY, float tmX, float tmY, float tmZ)
        {
            var g = Group(_root, "Cables");
            // розетки на задней стене (в координатах машины: стена z = 1.35 − 0.6)
            float wall = 0.742f;
            // шнур 220 В: из вилки C13 в разъёме на передней стенке паза — назад вдоль паза, наружу через открытый борт, вниз и по полу к розетке
            var power = new[] {
                new Vector3(iecX, iecY, iecZ - 0.004f), new Vector3(iecX, iecY - 0.001f, iecZ + 0.004f), new Vector3(iecX + 0.0055f, iecY - 0.0130f, iecZ + 0.0170f), new Vector3(iecX + 0.0150f, iecY - 0.0290f, iecZ + 0.0370f), new Vector3(hw + 0.006f, y0 + 0.003f, iecZ + 0.049f),
                new Vector3(hw + 0.024f, y0 - 0.03f, iecZ + 0.058f), new Vector3(hw + 0.045f, 0.25f, iecZ + 0.1f), new Vector3(hw + 0.055f, 0.012f, iecZ + 0.22f),
                new Vector3(0.36f, 0.007f, 0.42f), new Vector3(0.43f, 0.007f, 0.65f), new Vector3(0.45f, 0.05f, wall - 0.015f), new Vector3(0.45f, 0.2f, wall - 0.016f),
                new Vector3(0.45f, 0.297f, wall - 0.02f) };
            { int q = power.Length; power[q - 3] = new Vector3(0.45f, 0.05f, wall - 0.030f); power[q - 2] = new Vector3(0.45f, 0.20f, wall - 0.041f); power[q - 1] = new Vector3(0.45f, 0.280f, wall - 0.0455f); }
            MeshObj(g, "PowerCable", AdmMeshKit.Tube("power220film", OnFloor(power, 0.0035f), 0.0035f), Vector3.zero, Quaternion.identity, "Rubber", false);
            _cablesGroup = g;   // шнур терминала — BuildTerminalCord
            Box(g, "PowerPlug", new Vector3(0.45f, 0.32f, wall - 0.017f), new Vector3(0.038f, 0.046f, 0.03f), "PlasticBlack", false, 0.008f);
            var lan = new[] {
                // кабель клиента выходит из нижнего торца вилки RJ45 (вилка: y0 − 0.151…−0.129), не сквозь коннектор
                new Vector3(hw + 0.034f, y0 - 0.151f, rjZ), new Vector3(hw + 0.034f, y0 - 0.175f, rjZ + 0.001f), new Vector3(hw + 0.038f, y0 - 0.23f, rjZ + 0.012f),
                new Vector3(hw + 0.045f, 0.2f, rjZ + 0.06f),
                new Vector3(hw + 0.05f, 0.01f, rjZ + 0.16f), new Vector3(0.45f, 0.006f, 0.5f),
                new Vector3(0.6f, 0.006f, 0.66f), new Vector3(0.62f, 0.05f, wall - 0.012f), new Vector3(0.62f, 0.22f, wall - 0.013f), new Vector3(0.62f, 0.3f, wall - 0.014f) };
            { var ll = new List<Vector3>(lan); ll.RemoveRange(ll.Count - 3, 3); ll.Add(new Vector3(0.62f, 0.05f, wall - 0.050f)); ll.Add(new Vector3(0.62f, 0.20f, wall - 0.078f)); ll.Add(new Vector3(0.62f, 0.282f, wall - 0.092f)); ll.Add(new Vector3(0.62f, 0.312f, wall - 0.084f)); ll.Add(new Vector3(0.62f, 0.3195f, wall - 0.066f)); ll.Add(new Vector3(0.62f, 0.320f, wall - 0.048f)); lan = ll.ToArray(); }
            MeshObj(g, "LanCable", AdmMeshKit.Tube("lanfilm", OnFloor(lan, 0.0028f), 0.0028f), Vector3.zero, Quaternion.identity, "White", false);   // видео/фото 22.12: снаружи у паза белые кабели и чёрный витой, синего нет
            Box(g, "LanWallJack", new Vector3(0.62f, 0.32f, wall - 0.004f), new Vector3(0.07f, 0.07f, 0.018f), "White", false, 0.004f);
            Box(g, "LanPlug", new Vector3(0.62f, 0.31f, wall - 0.018f), new Vector3(0.014f, 0.016f, 0.024f), "PlasticClear", false, 0.002f);
        }

        static void BuildTerminal()
        {
            // По фото заказчика: Ingenico лежит сверху на крышке головы, справа сзади; рядом карта кассира
            float top = LidTop;
            var term = Node("terminal", _root, new Vector3(0.126f, top, 0.041f));
            var tt = term.transform;   // поворот −8° — после установки модели: размер меряется по осям
            // iCT220 по видео заказчика 26.12 и фото ЗИП T-06037 (AdmIct220.cs): клавиатура к пользователю, принтер к стене
            BuildIct220(tt);
            term.transform.localRotation = Quaternion.Euler(0, -8f, 0);
            BuildTerminalCord(tt.gameObject, tt);
            var hit = new GameObject("Hitbox"); hit.transform.SetParent(tt, false);
            hit.transform.localPosition = new Vector3(0, 0.03f, 0);
            hit.AddComponent<BoxCollider>().size = new Vector3(0.085f, 0.06f, 0.19f);
            // сервисная карта инженера (ID-1 85.6×54×0.76 мм) лежит на крышке рядом с терминалом, как на фото: чип и магнитная полоса
            var card = Group(_root, "EngineerCard");
            card.localPosition = new Vector3(0.02f, top + 0.0004f, -0.019f);
            card.localRotation = Quaternion.Euler(0, -78f, 0);
            // корпус — пластина со скруглёнными углами R 3.18 мм (ISO/IEC 7810), лицевая и оборотная стороны — наклейки с вырезом
            var outline = new Vector2[24];
            for (int c = 0, k = 0; c < 4; c++)
            {
                float cz = (c == 0 || c == 3) ? 0.027f - 0.00318f : -0.027f + 0.00318f;
                float cy = (c < 2) ? 0.0428f - 0.00318f : -0.0428f + 0.00318f;
                for (int q = 0; q < 6; q++, k++)
                {
                    float ang = (c * 90f + q * 18f) * Mathf.Deg2Rad;
                    outline[k] = new Vector2(cz + Mathf.Cos(ang) * 0.00318f, cy + Mathf.Sin(ang) * 0.00318f);
                }
            }
            MeshObj(card, "Body", AdmMeshKit.Prism("engineer_card", outline, 0.00076f, 0.0001f), Vector3.zero, Quaternion.Euler(0, 0, 90), "White", true);
            Decal(card, "Front", new Vector3(0, 0.0004f, 0), new Vector2(0.0856f, 0.054f), "T_EngineerCardFront", Quaternion.Euler(90, 0, 0), true);
            Decal(card, "Back", new Vector3(0, -0.0004f, 0), new Vector2(0.0856f, 0.054f), "T_EngineerCardBack", Quaternion.Euler(-90, 0, 0), true);
            // терминал, карта и провод терминала лежат на крышке: снимают крышку — поднимаются вместе с ней и не закрывают обзор
            var cover = _root.Find("top_cover");
            if (cover != null)
            {
                term.transform.SetParent(cover, true);
                card.SetParent(cover, true);
                if (_cablesGroup != null) { var tc = _cablesGroup.Find("TerminalCable"); if (tc != null) tc.SetParent(cover, true); }
            }
        }

        // ------------------------------------------------------------------ реквизит для видеоинструкции (только программа съёмки)
        /// <summary>Детали, которые в съёмке двигаются по отдельности: в общую сетку их не сливаем.</summary>
        static readonly string[] FilmKeep = { "ict_topcover", "mb_l1", "mb_l2", "mb_l3", "mb_l4", "UZO_Lever", "UZO_LeverSlot", "PowerCable", "PowerButton", "Led0", "Led1", "Led2", "PrnLed", "KeyCylinder", "KeyFace", "KeyNumber", "zone_pawl", "InsertArrow", "Cloth", "Piping", "PipingUpper", "LabelPocket", "Plunger", "BagSwitchPlunger", "BagSwitchTip", "DoorSwitchPin", "SW2Cap", "SW3Cap", "SW4Cap", "StopScrewStored", "StopScrewSocket", "SealTag", "SealTag2", "SealTail2", "ict_backcover" };

        static Transform FindIn(Transform root, string name) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }

        /// <summary>Вилка CEE 7/7, угловая: начало координат — донышко гнезда, +z — в розетку, шнур вниз.</summary>
        static void SchukoPlug(Transform g)
        {
            Cyl(g, "Core", new Vector3(0, 0, -0.0085f), new Vector3(0.0385f, 0.0170f, 0.0385f), "PlasticBlack", Quaternion.Euler(90, 0, 0));
            MeshObj(g, "Cap", AdmMeshKit.Lathe("fp_schuko", new[] { new Vector2(0.0212f, 0f), new Vector2(0.0212f, -0.0120f), new Vector2(0.0200f, -0.0165f), new Vector2(0.0160f, -0.0195f), new Vector2(0.0080f, -0.0206f), new Vector2(0.00001f, -0.0208f) }, 48), new Vector3(0, 0, -0.0172f), Quaternion.identity, "PlasticBlack", false);
            foreach (float px in new[] { -0.0095f, 0.0095f }) Cyl(g, "Pin", new Vector3(px, 0, 0.0085f), new Vector3(0.0048f, 0.0190f, 0.0048f), "Chrome", Quaternion.Euler(90, 0, 0));
            foreach (float cy in new[] { -0.0190f, 0.0190f }) Box(g, "Earth", new Vector3(0, cy, -0.0080f), new Vector3(0.0060f, 0.0014f, 0.0150f), "Zinc", false, 0f);
            MeshObj(g, "Boot", AdmMeshKit.Tube("fp_schuko_boot", new[] { new Vector3(0, -0.0120f, -0.0270f), new Vector3(0, -0.0300f, -0.0280f), new Vector3(0, -0.0440f, -0.0285f) }, 0.0062f, 14, 6), Vector3.zero, Quaternion.identity, "PlasticBlack", false);
        }

        /// <summary>Вилка RJ45: начало координат — торец, +z — в гнездо, шнур назад.</summary>
        static void Rj45(Transform g)
        {
            Box(g, "Body", new Vector3(0, 0, -0.0108f), new Vector3(0.0117f, 0.0081f, 0.0215f), "PlasticClear", false, 0.0006f);
            for (int k = 0; k < 8; k++) Box(g, "Pin", new Vector3((k - 3.5f) * 0.00102f, 0.0041f, -0.0040f), new Vector3(0.0005f, 0.0004f, 0.0062f), "Brass", false, 0f);
            Box(g, "Latch", new Vector3(0, -0.0056f, -0.0098f), new Vector3(0.0062f, 0.0012f, 0.0150f), "PlasticClear", false, 0.0003f).transform.localRotation = Quaternion.Euler(-9f, 0, 0);
// колпачок: прямоугольная муфта поверх хвоста корпуса, язычок над защёлкой и конус к шнуру — без щели между корпусом и колпачком
            Box(g, "BootSleeve", new Vector3(0, -0.0002f, -0.0245f), new Vector3(0.0130f, 0.0096f, 0.0090f), "White", false, 0.0012f);
            Box(g, "BootTongue", new Vector3(0, -0.0062f, -0.0212f), new Vector3(0.0070f, 0.0026f, 0.0120f), "White", false, 0.0010f);
            MeshObj(g, "Boot", AdmMeshKit.Lathe("fp_rj_boot", new[] { new Vector2(0.0046f, 0f), new Vector2(0.0044f, -0.0030f), new Vector2(0.0034f, -0.0095f), new Vector2(0.0030f, -0.0105f) }, 32), new Vector3(0, 0, -0.0285f), Quaternion.identity, "White", false);
        }

        static Vector3[] CoilPath(float R0, int turns, float r)
        {
            var o = new List<Vector3> { new Vector3(-R0 - 0.020f, r, -0.060f), new Vector3(-R0 - 0.006f, r, -0.035f) };
            for (int k = 0; k <= turns * 14; k++)
            {
                float a = Mathf.PI + k / 14f * 2f * Mathf.PI, w = k / 14f, q = Mathf.Sin(w * 2.1f);
                o.Add(new Vector3(Mathf.Cos(a) * (R0 + 0.006f * q), r + r * 1.7f * (Mathf.Floor(w) % 3) + 0.0012f * (1f + q), Mathf.Sin(a) * (R0 * 0.82f + 0.005f * Mathf.Cos(w * 3.3f))));
            }
            var e = o[o.Count - 1]; o.Add(e + new Vector3(0.004f, 0.002f, 0.030f)); o.Add(new Vector3(-R0 + 0.030f, r, 0.105f)); o.Add(new Vector3(-R0 + 0.062f, r, 0.125f));
            return o.ToArray();
        }

        /// <summary>На новых мешках сверху рамы табличка с крупным серийным номером (фото заказчика 26.12), а не «Установка мешка в АДМ».</summary>
        static void NewBagLabel(Transform bag, string tex)
        {
            var q = FindIn(bag, "InstallSticker"); if (q == null) { Debug.LogError("ADM Film: нет таблички на раме мешка"); return; }
            q.GetComponent<Renderer>().sharedMaterial = TexMat(tex, false, 0.35f); q.localScale = new Vector3(0.1240f, 0.0340f, 1f);
        }

        static void BuildFilmProps()
        {
            const float wall = 0.742f; var ident = Quaternion.identity; var ax = Quaternion.Euler(90, 0, 0);
            // --- розетки: накладные, белые; вместо условных коробочек
            var sk = GameObject.Find("Socket"); if (sk != null) UnityEngine.Object.DestroyImmediate(sk);
            foreach (var n in new[] { "PowerPlug", "LanWallJack", "LanPlug" }) { var t = _cablesGroup.Find(n); if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject); }
            var so = Group(_cablesGroup, "fp_socket220"); so.localPosition = new Vector3(0.45f, 0.32f, wall);
            MeshObj(so, "Frame", AdmMeshKit.FrameRing("fp_sock", 0.0820f, 0.0820f, 0.0080f, 0.0185f, 0.0185f, 0.0635f, 0.0635f, 0.0010f, 0.0025f, 0.0340f), new Vector3(-0.0410f, -0.0410f, -0.0340f), ident, "White", false);
            MeshObj(so, "Face", AdmMeshKit.HolePlate("fp_sock_face", 0.0228f, 0.0214f, 0.0160f, 64), new Vector3(0, 0, -0.0336f), Quaternion.Euler(-90, 0, 0), "White", false);
            Cyl(so, "Bottom", new Vector3(0, 0, -0.0172f), new Vector3(0.0430f, 0.0010f, 0.0430f), "White", ax);
            foreach (float px in new[] { -0.0095f, 0.0095f }) Cyl(so, "PinHole", new Vector3(px, 0, -0.0178f), new Vector3(0.0054f, 0.0006f, 0.0054f), "Void", ax);
            foreach (float cy in new[] { -0.0200f, 0.0200f }) Box(so, "Earth", new Vector3(0, cy, -0.0250f), new Vector3(0.0065f, 0.0012f, 0.0130f), "Zinc", false, 0f);
            var pl = Group(_cablesGroup, "fp_plug220"); pl.localPosition = new Vector3(0.45f, 0.32f, wall - 0.0172f); SchukoPlug(pl);
            var ln = Group(_cablesGroup, "fp_lanwall"); ln.localPosition = new Vector3(0.62f, 0.32f, wall);
            MeshObj(ln, "Frame", AdmMeshKit.FrameRing("fp_lanw", 0.0660f, 0.0660f, 0.0060f, 0.0260f, 0.0268f, 0.0400f, 0.0392f, 0.0008f, 0.0020f, 0.0300f), new Vector3(-0.0330f, -0.0330f, -0.0300f), ident, "White", false);
            Box(ln, "Hole", new Vector3(0, 0, -0.0100f), new Vector3(0.0138f, 0.0122f, 0.0010f), "Void", false, 0f);
            // гнездо по форме вилки: сверху полка, снизу паз под защёлку
            Box(ln, "HoleTop", new Vector3(0, 0.0055f, -0.0202f), new Vector3(0.0138f, 0.0014f, 0.0190f), "White", false, 0f);
            foreach (float sx in new[] { -1f, 1f }) Box(ln, "HoleSide", new Vector3(sx * 0.0052f, -0.0053f, -0.0202f), new Vector3(0.0034f, 0.0017f, 0.0190f), "White", false, 0f);
            for (int k = 0; k < 8; k++) Box(ln, "Contact", new Vector3((k - 3.5f) * 0.00102f, 0.0042f, -0.0190f), new Vector3(0.0004f, 0.0005f, 0.0110f), "Brass", false, 0f).transform.localRotation = Quaternion.Euler(-18f, 0, 0);
            Box(ln, "Label", new Vector3(0, 0.0170f, -0.0301f), new Vector3(0.0260f, 0.0070f, 0.0002f), "Capron", false, 0f);
            var lp = Group(_cablesGroup, "fp_rj45w"); lp.localPosition = new Vector3(0.62f, 0.32f, wall - 0.0190f); Rj45(lp);
            // --- со стороны АДМ: вилка RJ45 в переходнике, вилка C13 одним узлом
            var ep = FindIn(_root, "EthPlug");
            if (ep != null)
            {
                var g = Group(ep.parent, "fp_rj45a"); g.localPosition = ep.localPosition + new Vector3(0, 0.0165f, 0); g.localRotation = Quaternion.Euler(-90, 0, 0); Rj45(g);
                UnityEngine.Object.DestroyImmediate(ep.gameObject);
            }
            var c13 = FindIn(_root, "PlugC13");
            if (c13 != null)
            {
                var g = Group(c13.parent, "fp_c13"); var kids = new List<Transform>(); foreach (Transform t in c13.parent) if (t.name.StartsWith("Plug")) kids.Add(t);
                foreach (var t in kids) t.SetParent(g, true);
            }
            // --- смотанный кабель 220 В, как лежит в сейфе: четыре витка под стяжкой, на концах обе вилки
            {
                var g = Group(_root, "fp_coil"); const float r = 0.0035f; var cp = CoilPath(0.0600f, 5, r);
                MeshObj(g, "Coil", AdmMeshKit.Tube("fp_coil", cp, r, 12, 4), Vector3.zero, ident, "Rubber", false);
                var a = Group(g, "PlugA"); var d = (cp[0] - cp[1]).normalized; a.localPosition = cp[0] + d * 0.0440f + new Vector3(0, 0.0180f, 0); a.localRotation = Quaternion.LookRotation(Vector3.up, d) * Quaternion.Euler(0, 0, 0); a.localPosition = cp[0] + d * 0.0440f + new Vector3(0, 0.0290f, 0); SchukoPlug(a);
                var b = Group(g, "PlugB"); int m = cp.Length; var d2 = (cp[m - 1] - cp[m - 2]).normalized; b.localPosition = cp[m - 1]; b.localRotation = Quaternion.LookRotation(d2, Vector3.up);
                Box(b, "Body", new Vector3(0, 0.0095f, 0.0390f), new Vector3(0.0275f, 0.0205f, 0.0290f), "PlasticBlack", false, 0.0040f); Box(b, "Neck", new Vector3(0, 0.0065f, 0.0200f), new Vector3(0.0130f, 0.0118f, 0.0120f), "PlasticBlack", false, 0.0020f); Cyl(b, "Boot", new Vector3(0, 0.0045f, 0.0060f), new Vector3(0.0090f, 0.0220f, 0.0090f), "PlasticBlack", ax);
                Box(g, "Tie", new Vector3(0.0600f, 0.0110f, 0), new Vector3(0.0260f, 0.0260f, 0.0036f), "Capron", false, 0.0010f);
            }
            // --- ключ сервисной зоны: плоский никелированный, на кольце (v5_printer_key); начало — упор головки, +z — в замок
            {
                var g = Group(_root, "fp_key");
                // ключ СЗ АДМ 4–5 (фото заказчика 26.12): полированная головка-трапеция 30 мм с отверстием в углу, плоское перо 9 мм с фрезерованными дорожками
                var kp = new List<Vector2>(); void Arc(float cz, float cy, float r, float a0, float a1, int n) { for (int k = 0; k <= n; k++) { float q = Mathf.Lerp(a0, a1, k / (float)n) * Mathf.Deg2Rad; kp.Add(new Vector2(cz + Mathf.Cos(q) * r, cy + Mathf.Sin(q) * r) * 0.001f); } }
                kp.Add(new Vector2(0f, 0.0044f)); kp.Add(new Vector2(0f, 0.0058f)); Arc(-1.2f, 5.6f, 0.9f, 20f, 100f, 3); kp.Add(new Vector2(-0.0036f, 0.0062f)); kp.Add(new Vector2(-0.0044f, 0.0068f)); Arc(-20.6f, 12.6f, 3.0f, 70f, 170f, 7);
                for (int k = 1; k < 8; k++) { float y = Mathf.Lerp(12.4f, -12.4f, k / 8f); kp.Add(new Vector2(-23.6f - 2.4f * (1f - y * y / 156f), y) * 0.001f); }
                Arc(-20.6f, -12.6f, 3.0f, 190f, 290f, 7); kp.Add(new Vector2(-0.0044f, -0.0068f)); kp.Add(new Vector2(-0.0036f, -0.0062f)); Arc(-1.2f, -5.6f, 0.9f, 260f, 340f, 3); kp.Add(new Vector2(0f, -0.0058f)); kp.Add(new Vector2(0f, -0.0044f));
                kp.Add(new Vector2(0.0300f, -0.0044f)); kp.Add(new Vector2(0.0318f, -0.0028f)); kp.Add(new Vector2(0.0318f, 0.0028f)); kp.Add(new Vector2(0.0300f, 0.0044f));
                var eye = new Vector2(-0.0172f, -0.0082f); // (Z,Y), нижний угол со стороны кольца
                MeshObj(g, "Bow", AdmMeshKit.Plate("fp_key_body", kp.ToArray(), 0.0023f, 'x', eye, 0.0024f), Vector3.zero, ident, "Chrome", false);
                var tr1 = new[] { new Vector2(0f, 1.5f), new Vector2(14.8f, 2.0f), new Vector2(18f, 3.7f), new Vector2(20f, 2.6f), new Vector2(25.8f, 2.3f), new Vector2(29.4f, 3.9f) };
                var tr2 = new[] { new Vector2(0f, -0.7f), new Vector2(13.2f, -0.6f), new Vector2(15.8f, -2.9f), new Vector2(19f, -0.6f), new Vector2(27.5f, -1.5f), new Vector2(31.4f, -1.0f) };
                foreach (float sx in new[] { -1f, 1f })
                {
                    int ti = 0; foreach (var tr in new[] { tr1, tr2 }) for (int k = 0; k + 1 < tr.Length; k++, ti++)
                    {
                        Vector2 a = tr[k], b = tr[k + 1], m = (a + b) / 2f; float len = (b - a).magnitude + 0.7f, an = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                        for (int w = 0; w < 3; w++) Box(g, "Groove", new Vector3(sx * (0.00116f + (w == 1 ? 0f : 0.00003f)), (m.y + (w - 1) * 0.52f) * 0.001f, m.x * 0.001f), new Vector3(0.00008f, 0.00048f, len * 0.001f), w == 1 ? "BrassDark" : "Brass", false, 0f).transform.localRotation = Quaternion.Euler(-an, 0, 0);
                    }
                    Box(g, "Tip", new Vector3(sx * 0.00115f, 0f, 0.0309f), new Vector3(0.0001f, 0.0062f, 0.0016f), "Brass", false, 0f);
                }
                // Касательная в верхней точке витков совпадает с осью отверстия X.
                // Под весом кольца проволока опускается к нижней кромке отверстия.
                const float ringR = 0.0118f, wireR = 0.00062f;
                var tilt = Quaternion.AngleAxis(12f, Vector3.right);
                var eyeCenter = new Vector3(0, eye.y, eye.x);
                foreach (float offset in new[] { -0.00067f, 0.00067f })
                {
                    var center = eyeCenter + tilt * new Vector3(0, -ringR - 0.00145f, offset);
                    MeshObj(g, "Ring", AdmMeshKit.Torus(ringR, wireR), center, tilt, "Chrome", false);
                }
                // стяжка, которой ключ пристёгнут к направляющей мешка: белая петля через полку и кольцо
                var t = Group(_root, "fp_tie"); t.localPosition = new Vector3(BagX - 0.0960f, 0.4750f, -0.2250f); t.localRotation = Quaternion.Euler(0, 180f, 0);   // левая направляющая (заказчик, 26.12)
                var lp2 = new List<Vector3>(); for (int k = 0; k <= 24; k++) { float q = k / 24f * 2f * Mathf.PI; lp2.Add(new Vector3(Mathf.Sin(q) * 0.0095f, -0.0085f + Mathf.Cos(q) * 0.0175f, 0)); }
                MeshObj(t, "Loop", AdmMeshKit.Tube("fp_tie", lp2.ToArray(), 0.0012f, 8, 2), Vector3.zero, ident, "Capron", false);
                Box(t, "Head", new Vector3(-0.0020f, -0.0275f, 0), new Vector3(0.0056f, 0.0052f, 0.0058f), "Capron", false, 0.0006f);
                var tl = new[] { new Vector3(-0.0020f, -0.0290f, 0), new Vector3(-0.0012f, -0.0500f, 0.0004f), new Vector3(0.0018f, -0.0780f, 0.0010f), new Vector3(0.0066f, -0.1060f, 0.0014f), new Vector3(0.0120f, -0.1240f, 0.0012f) };
                for (int k = 0; k + 1 < tl.Length; k++) { var d = tl[k + 1] - tl[k]; Box(t, "Tail", (tl[k] + tl[k + 1]) / 2f, new Vector3(0.0012f, d.magnitude + 0.0010f, 0.0036f), "Capron", false, 0f).transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized); }
            }
            // --- коробки «CASH BAG» (фото заказчика 26.12): самосборные, лежат плашмя; крышка с передним клапаном откидывается назад. Перёд — к −z
            void Mailer(Transform b, string flap, float W, float H, float D, float th, string m, Action<Transform> print)
            {
                Box(b, "Bottom", new Vector3(0, th / 2f, 0), new Vector3(W, th, D), m, false, 0.0004f); Box(b, "Front", new Vector3(0, H / 2f - 0.0020f, -D / 2f + th * 1.5f), new Vector3(W - 0.0004f, H - 0.0040f, th), m, false, 0.0004f); Box(b, "Back", new Vector3(0, H / 2f - 0.0004f, D / 2f - th / 2f), new Vector3(W, H - 0.0008f, th), m, false, 0.0008f);
                foreach (float sx in new[] { -1f, 1f }) { Box(b, "Side", new Vector3(sx * (W - th) / 2f, H / 2f - 0.0015f, 0), new Vector3(th, H - 0.0030f, D - th), m, false, 0.0008f); Box(b, "SideIn", new Vector3(sx * (W / 2f - th * 1.5f), H / 2f - 0.0040f, 0), new Vector3(th, H - 0.0080f, D - th * 4f), m, false, 0.0004f); }
                var f = Group(b, flap); f.localPosition = new Vector3(0, H, D / 2f);
                Box(f, "Top", new Vector3(0, -th / 2f, -D / 2f), new Vector3(W, th, D), m, false, 0.0009f); Box(f, "FrontFlap", new Vector3(0, -H / 2f, -D + th / 2f), new Vector3(W, H - 0.0010f, th), m, false, 0.0009f);
                foreach (float sx in new[] { -1f, 1f }) Box(f, "Ear", new Vector3(sx * (W / 2f - th * 2.6f), -0.0260f, -D / 2f), new Vector3(th * 0.8f, 0.0460f, D - 0.0500f), m, false, 0.0004f);
                print(f);
            }
            var spare = FindIn(_root, "SpareBag");
            for (int i = 1; i <= 2; i++)
            {
                const float W = 0.2380f, H = 0.1180f, D = 0.3400f, th = 0.0028f; var b = Group(_root, "fp_box" + i);
                Mailer(b, "fp_flap" + i, W, H, D, th, "KraftBag", f => { var q = Decal(f, "Print", new Vector3(0, -H / 2f, -D - 0.00025f), new Vector2(W - 0.0010f, H - 0.0010f), "T_CashBag"); q.GetComponent<Renderer>().sharedMaterial = TexMat("T_CashBag", false, 0.08f); });
                if (spare != null)
                {
                    var hold = Group(b, "fp_fold" + i); var fb = UnityEngine.Object.Instantiate(spare.gameObject, hold).transform; fb.name = "Fold"; fb.localPosition = Vector3.zero; fb.localRotation = ident; fb.localScale = spare.localScale;
                    foreach (var cn in new[] { "SpareCloth", "SpareStrap" }) { var ct = FindIn(fb, cn); if (ct != null) ct.localPosition += new Vector3(0, 0.0170f, 0); }   // ткань заправлена в раму
                    float H2 = BagFrameH, zf2 = -BagFrameD / 2f; Vector3 P(float px, float py, float pz) => new Vector3(px * 0.001f, py * 0.001f - H2 / 2f, zf2 + pz * 0.001f);
                    NewBagLabel(fb, "T_BagSn" + i);
                    // пломба створки: отведена вправо, чтобы был виден серийный номер
                    Cyl(fb, "SealPin", P(0, 103.2f, 1.5f), new Vector3(0.0067f, 0.0080f, 0.0067f), "Chrome", Quaternion.Euler(90, 0, 0));
                    MeshObj(fb, "SealLoop", AdmMeshKit.Tube("fold_seal1_loop", new[] { P(38f, 77f, -2f), P(21f, 93f, -1.5f), P(6f, 105f, 0f), P(0, 106.6f, 0f), P(-5f, 102f, 0f), P(1f, 88f, -1f), P(18f, 76f, -2f), P(36f, 71f, -2.5f) }, 0.0014f, 8, 6), Vector3.zero, ident, "SealRed", false);
                    SealTag(fb, "SealTag", P(40f, 72f, -4.5f), Quaternion.Euler(0, 0, 38f), i == 1 ? "T_SealG1" : "T_SealG3");
                    MeshObj(fb, "SealTail", AdmMeshKit.Tube("fold_seal1_tail", new[] { P(40f, 74f, -5f), P(60f, 84f, -7f), P(84f, 92f, -8f), P(106f, 94f, -8f) }, 0.0012f, 8, 6), Vector3.zero, ident, "SealRed", false);
                    // бок мешка выбился из-под рамы справа, на нём молния с собачкой и второй пломбой (заказчик, 26.12: пломба на ткани, не на раме); в коробке скрыт
                    var side = Group(fb, "fp_side" + i); var sc = FindIn(fb, "SpareCloth");
                    if (sc != null)
                    {
                        var cl = UnityEngine.Object.Instantiate(sc.gameObject, side).transform; cl.name = "SideCloth"; cl.localRotation = ident; cl.localScale = new Vector3(0.80f, 0.62f, 0.95f); cl.localPosition = Vector3.zero;
                        var mb = cl.GetComponent<MeshFilter>().sharedMesh.bounds; var cc = Vector3.Scale(mb.center, cl.localScale); var ce = Vector3.Scale(mb.extents, cl.localScale);
                        var at = P(118f, 0f, 118f); cl.localPosition = new Vector3(at.x, at.y + ce.y - 0.004f, at.z) - cc; float ty = ce.y * 2f * 1000f - 5f;
                        var zp = new Vector3[9]; for (int k = 0; k < 9; k++) zp[k] = P(158f + 6f * Mathf.Sin(k * 0.7f), ty - 6f - 1.2f * Mathf.Abs(k - 4), 48f + k * 16f); MeshObj(side, "Zip", AdmMeshKit.Tube("fold_zip", zp, 0.0021f, 8, 4), Vector3.zero, ident, "BagPiping", false);
                        Box(side, "ZipPull", P(159f, ty - 3f, 62f), new Vector3(0.0070f, 0.0040f, 0.0150f), "Chrome", false, 0.0008f);
                        MeshObj(side, "SealLoop2", AdmMeshKit.Tube("fold_seal2_loop2", new[] { P(166f, ty - 2f, 40f), P(156f, ty + 3f, 52f), P(156f, ty + 1f, 64f), P(164f, ty + 3f, 62f), P(168f, ty - 1f, 42f) }, 0.0014f, 8, 6), Vector3.zero, ident, "SealRed", false);
                        SealTag(side, "SealTag2", P(168f, ty - 1f, 36f), Quaternion.Euler(0, -24f, 0) * Quaternion.Euler(68f, 0, 0), i == 1 ? "T_SealG2" : "T_SealG4");
                        MeshObj(side, "SealTail2", AdmMeshKit.Tube("fold_seal2_tail2", new[] { P(168f, ty, 38f), P(182f, ty - 4f, 60f), P(196f, ty * 0.5f, 86f), P(204f, 3f, 112f) }, 0.0012f, 8, 6), Vector3.zero, ident, "SealRed", false);
                    }
                    Bounds bb = default; bool any = false; foreach (var r in fb.GetComponentsInChildren<Renderer>(true)) { if (r.name.StartsWith("Seal") || r.transform.IsChildOf(side)) continue; if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
                    var c = hold.InverseTransformPoint(bb.center); fb.localPosition = new Vector3(-c.x, -c.y + bb.extents.y + 0.0030f, -c.z + 0.0040f);
                    Debug.Log($"ADM Film: мешок в коробке {bb.size * 1000f}");
                }
            }
            // банк — ГПБ: пломбы синие, «Банк ГПБ(АО) ОПЕЧАТАНО»
            foreach (var r in _root.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial == Mat("SealRed")) r.sharedMaterial = Mat("SealBlue");
            var fullBag = FindIn(_root, "bag"); if (fullBag != null) foreach (var r in fullBag.GetComponentsInChildren<Renderer>(true)) if (r.name == "SealPrint") r.sharedMaterial = TexMat(r.transform.parent.name == "SealTag" ? "T_SealG3" : "T_SealG4", false, 0.5f);
            if (fullBag != null) NewBagLabel(fullBag, "T_BagSn2");   // в сейф ставим второй мешок
            // --- ровная купюра (условная, учебная) для внесения: 150×65 мм, чуть прогнута; начало — середина, длина вдоль z
            {
                var g = Group(_root, "fp_bill"); g.localPosition = new Vector3(0, -3f, 0); const int nz = 24, nx = 2; var vv = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
                for (int sd = 0; sd < 2; sd++) for (int i = 0; i <= nz; i++) for (int j = 0; j <= nx; j++) { float a = i / (float)nz, b = j / (float)nx; vv.Add(new Vector3((b - 0.5f) * 0.065f, 0.0016f * Mathf.Sin((1f - a) * Mathf.PI) + (sd == 0 ? 0.0001f : 0f), (a - 0.5f) * 0.150f)); uv.Add(new Vector2(a, 1f - b)); }
                int off = (nz + 1) * (nx + 1); for (int i = 0; i < nz; i++) for (int j = 0; j < nx; j++) { int q = i * (nx + 1) + j, w = q + nx + 1; tr.AddRange(new[] { q, w, q + 1, q + 1, w, w + 1, off + q, off + q + 1, off + w, off + q + 1, off + w + 1, off + w }); }
                var me = new Mesh(); me.SetVertices(vv); me.SetUVs(0, uv); me.SetTriangles(tr, 0); me.RecalculateNormals(); MeshObj(g, "Bill", AdmMeshKit.Save("fp_bill", me), Vector3.zero, ident, "White", false).GetComponent<Renderer>().sharedMaterial = TexMat("T_TrainNote", false, 0.15f);
            }
            // --- замятая купюра (условная, учебная): три сгиба «гармошкой»; начало — середина, длина вдоль z
            {
                var g = Group(_root, "fp_note"); g.localPosition = new Vector3(0, -3f, 0); const int nz = 36, nx = 6; var vv = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
                for (int sd = 0; sd < 2; sd++) for (int i = 0; i <= nz; i++) for (int j = 0; j <= nx; j++) { float a = i / (float)nz, b = j / (float)nx; vv.Add(new Vector3((b - 0.5f) * 0.065f, 0.0060f * Mathf.Abs(Mathf.Sin(a * 9.4f + b * 0.9f)) + 0.0020f * Mathf.Sin(b * 5f + a * 4f) + (sd == 0 ? 0.0001f : 0f), (a - 0.5f) * 0.118f)); uv.Add(new Vector2(a, b)); }
                int off = (nz + 1) * (nx + 1); for (int i = 0; i < nz; i++) for (int j = 0; j < nx; j++) { int q = i * (nx + 1) + j, w = q + nx + 1; tr.AddRange(new[] { q, w, q + 1, q + 1, w, w + 1, off + q, off + q + 1, off + w, off + q + 1, off + w + 1, off + w }); }
                var me = new Mesh(); me.SetVertices(vv); me.SetUVs(0, uv); me.SetTriangles(tr, 0); me.RecalculateNormals(); MeshObj(g, "Note", AdmMeshKit.Save("fp_note", me), Vector3.zero, ident, "White", false).GetComponent<Renderer>().sharedMaterial = TexMat("T_TrainNote", false, 0.15f);
            }
            // --- терминал приезжает в своей коробке: поверх коробок с мешками, полоска с адресом спереди
            {
                var b = Group(_root, "fp_tbox"); b.localPosition = new Vector3(0, -3f, 0);
                Mailer(b, "fp_tflap", 0.1850f, 0.1020f, 0.2350f, 0.0025f, "KraftTerm", f => Decal(f, "Label", new Vector3(0.0010f, -0.0490f, -0.2350f - 0.0003f), new Vector2(0.1790f, 0.0199f), "T_TermBoxLabel", Quaternion.Euler(0, 0, 0.8f)));
            }
            // --- анкеры под заглушками: болт М12 с шайбой, притянут к полу
            for (int i = 1; i <= 4; i++)
            {
                var pg = FindIn(_root, "anchor_plug_" + i); if (pg == null) continue;
                var g = Group(pg.parent, "fp_anchor" + i); g.localPosition = pg.localPosition;
                Cyl(g, "Washer", new Vector3(0, -0.0118f, 0), new Vector3(0.0300f, 0.0024f, 0.0300f), "Zinc"); Cyl(g, "WasherHole", new Vector3(0, -0.0105f, 0), new Vector3(0.0215f, 0.0003f, 0.0215f), "Zinc");
                var hx = MeshObj(g, "Hex", AdmMeshKit.UnitCyl(6), new Vector3(0, -0.0068f, 0), Quaternion.Euler(0, 17f + i * 23f, 0), "Zinc", false); hx.transform.localScale = new Vector3(0.0215f, 0.0037f, 0.0215f);
                Cyl(g, "HexTop", new Vector3(0, -0.0030f, 0), new Vector3(0.0165f, 0.0006f, 0.0165f), "Zinc");
            }
            // --- транспортировочный (стопорный) винт М4×35 DIN 967 в торце двери: +y — наружу
            var sh = FindIn(_root, "StopHole");
            if (sh != null)
            {
                var g = Group(sh.parent, "fp_stopscrew"); g.localPosition = sh.localPosition; g.localRotation = Quaternion.Euler(0, 0, -90);
                Cyl(g, "Shank", new Vector3(0, -0.0170f, 0), new Vector3(0.0040f, 0.0350f, 0.0040f), "Zinc"); for (int k = 0; k < 24; k++) Cyl(g, "Thread", new Vector3(0, -0.0020f - k * 0.0014f, 0), new Vector3(0.0045f, 0.0005f, 0.0045f), "Zinc");
                Cyl(g, "Collar", new Vector3(0, 0.0009f, 0), new Vector3(0.0098f, 0.0011f, 0.0098f), "Zinc");
                MeshObj(g, "Head", AdmMeshKit.Lathe("fp_stop_head", new[] { new Vector2(0.0038f, 0f), new Vector2(0.0038f, -0.0012f), new Vector2(0.0031f, -0.0021f), new Vector2(0.0018f, -0.0026f), new Vector2(0.00001f, -0.0028f) }, 32), new Vector3(0, 0.0014f, 0), ax, "Zinc", false);
                foreach (float qa in new[] { 45f, 135f }) Box(g, "Slot", new Vector3(0, 0.0041f, 0), new Vector3(0.0036f, 0.0005f, 0.0008f), "Void", false, 0f).transform.localRotation = Quaternion.Euler(0, qa, 0);
            }
            // --- роликовый фиксатор зоны валидатора (v5_validator_sensor_latch_pedestal): оцинкованная скоба с двумя белыми роликами рядом с концевиком
            var vs = FindIn(_root, "sens_validator_pos");
            if (vs != null)
            {
                var g = Group(vs, "fp_latch"); g.localPosition = new Vector3(-0.0428f, -0.0118f, -0.0011f);   // на двух резьбовых втулках площадки, с другой стороны от красных наконечников (фото и заказчик 26.12)
                // снятый фиксатор в руке (фото заказчика 26.12): основание с двумя пазами, винты М3 под шестигранник с шайбами, короб с заклёпкой, две пары лап с роликами Ø9
                Box(g, "Base", new Vector3(0, 0.0006f, 0), new Vector3(0.0340f, 0.0011f, 0.0140f), "Zinc", false, 0.0005f);
                foreach (float sx in new[] { -0.0112f, 0.0112f })
                {
                    Box(g, "BaseSlot", new Vector3(sx, 0.0012f, -0.0002f), new Vector3(0.0034f, 0.0002f, 0.0092f), "Void", false, 0f);
                    var sg = Group(g, "fp_latchscrew" + (sx < 0 ? "L" : "R")); sg.localPosition = new Vector3(sx, 0.0012f, -0.0012f);
                    Cyl(sg, "Washer", new Vector3(0, 0.0003f, 0), new Vector3(0.0068f, 0.0003f, 0.0068f), "Zinc");
                    MeshObj(sg, "Head", AdmMeshKit.Lathe("fp_latch_cap", new[] { new Vector2(0.00275f, 0f), new Vector2(0.00275f, -0.0026f), new Vector2(0.0024f, -0.0030f), new Vector2(0.00165f, -0.0030f), new Vector2(0.00155f, -0.0028f) }, 28), new Vector3(0, 0.0006f, 0), ax, "Chrome", false);
                    var hx = MeshObj(sg, "Hex", AdmMeshKit.UnitCyl(6), new Vector3(0, 0.0032f, 0), Quaternion.Euler(0, 15f, 0), "Void", false); hx.transform.localScale = new Vector3(0.0031f, 0.0002f, 0.0031f);
                }
                Box(g, "Back", new Vector3(0, 0.0078f, 0.0060f), new Vector3(0.0176f, 0.0150f, 0.0011f), "Zinc", false, 0.0003f);
                Box(g, "Top", new Vector3(0, 0.0153f, 0.0008f), new Vector3(0.0176f, 0.0011f, 0.0116f), "Zinc", false, 0.0004f);
                var dome = AdmMeshKit.Lathe("fp_rivet_dome", new[] { new Vector2(0.0024f, 0f), new Vector2(0.0022f, -0.0006f), new Vector2(0.0014f, -0.0011f), new Vector2(0.00001f, -0.0013f) }, 24);
                MeshObj(g, "TopRivet", dome, new Vector3(0, 0.0158f, -0.0014f), ax, "Chrome", false);
                {
                    var am = new List<Vector2> { new Vector2(0.0002f, -0.0010f), new Vector2(0.0074f, -0.0010f), new Vector2(0.0086f, -0.0080f) }; Vector2 Rp = new Vector2(0.0043f, -0.0150f);
                    for (int k = 0; k <= 10; k++) { float q = Mathf.Lerp(10f, -200f, k / 10f) * Mathf.Deg2Rad; am.Add(Rp + new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * 0.0042f); }
                    am.Add(new Vector2(0.0011f, -0.0122f)); for (int k = 0; k <= 8; k++) { float q = Mathf.Lerp(-68f, 72f, k / 8f) * Mathf.Deg2Rad; am.Add(new Vector2(0f, -0.0078f) + new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * 0.0037f); }
                    am.Add(new Vector2(0.0002f, -0.0040f));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var pl2 = am.ConvertAll(v => new Vector2(v.x * sx, v.y)); if (sx < 0) pl2.Reverse(); var arm = AdmMeshKit.Plate(sx < 0 ? "fp_latch_armL" : "fp_latch_armR", pl2.ToArray(), 0.0011f, 'y');
                        MeshObj(g, "Arm", arm, new Vector3(0, 0.0134f, 0), ident, "Zinc", false); MeshObj(g, "Arm", arm, new Vector3(0, 0.0046f, 0), ident, "Zinc", false);
                        Cyl(g, "Roller", new Vector3(sx * Rp.x, 0.0090f, Rp.y), new Vector3(0.0092f, 0.0076f, 0.0092f), "White"); MeshObj(g, "Axle", dome, new Vector3(sx * Rp.x, 0.0139f, Rp.y), ax, "Chrome", false);
                    }
                }
                var sp = new List<Vector3>(); for (int k = 0; k <= 60; k++) { float q = k / 10f * 2f * Mathf.PI; sp.Add(new Vector3(-0.0052f + k / 60f * 0.0104f, 0.0075f + Mathf.Cos(q) * 0.0018f, -0.0015f + Mathf.Sin(q) * 0.0018f)); }
                MeshObj(g, "Spring", AdmMeshKit.Tube("fp_latch_spring", sp.ToArray(), 0.0003f, 6, 1), Vector3.zero, ident, "Chrome", false);
            }
            // --- винты крышки АДМ: каждый одним узлом
            var tc = FindIn(_root, "top_cover");
            if (tc != null)
            {
                var ws = new List<Transform>(); foreach (Transform t in tc) if (t.name == "LidScrewWasher") ws.Add(t);
                for (int i = 0; i < ws.Count; i++)
                {
                    var g = Group(tc, "fp_lidscrew" + i); g.localPosition = ws[i].localPosition; var kids = new List<Transform>();
                    foreach (Transform t in tc) if (t.name.StartsWith("LidScrew") && Mathf.Abs(t.localPosition.x - g.localPosition.x) < 0.006f) kids.Add(t);
                    foreach (var t in kids) t.SetParent(g, true);
                    Cyl(g, "Shank", new Vector3(0, 0, 0.0050f), new Vector3(0.0029f, 0.0100f, 0.0029f), "Zinc", ax);
                }
            }
            // --- телефон инженера: экраном к себе (−z), камера смотрит в +z; картинку на экран даёт FilmDirector
            {
                var g = Group(_root, "fp_phone");
                // скруглённый корпус в металлической рамке, чёрное стекло, экран камеры; живая картинка — в окне снимка
                Vector2[] RR(float w, float h, float r) { var o = new List<Vector2>(); for (int c = 0; c < 4; c++) for (int k = 0; k <= 10; k++) { float a = (c * 90f + k * 9f) * Mathf.Deg2Rad; o.Add(new Vector2((c == 0 || c == 3 ? 1 : -1) * (w / 2f - r) + Mathf.Cos(a) * r, (c < 2 ? 1 : -1) * (h / 2f - r) + Mathf.Sin(a) * r)); } return o.ToArray(); }
                MeshObj(g, "Body", AdmMeshKit.Plate("fp_ph_body", RR(0.0750f, 0.1560f, 0.0118f), 0.0064f, 'z'), Vector3.zero, ident, "Chrome", false);
                MeshObj(g, "Edge", AdmMeshKit.Plate("fp_ph_edge", RR(0.0738f, 0.1548f, 0.0112f), 0.0076f, 'z'), Vector3.zero, ident, "ChromeDark", false);
                MeshObj(g, "Glass", AdmMeshKit.Plate("fp_ph_glass", RR(0.0730f, 0.1540f, 0.0108f), 0.0080f, 'z'), Vector3.zero, ident, "PlasticBlack", false);
                var ui = Decal(g, "Ui", new Vector3(0, 0, -0.00408f), new Vector2(0.0690f, 0.1400f), "T_PhoneUi"); { var um = new Material(TexMat("T_PhoneUi", false, 0.1f)); um.EnableKeyword("_EMISSION"); um.SetTexture("_EmissionMap", Tex("T_PhoneUi")); um.SetColor("_EmissionColor", Color.white * 0.75f); um.color = Color.black; AssetDatabase.CreateAsset(um, $"{MatDir}/M_PhoneUiLit.mat"); ui.GetComponent<Renderer>().sharedMaterial = um; }
                foreach (float by in new[] { 0.0260f, 0.0120f }) Box(g, "SideKey", new Vector3(0.0378f, by, 0), new Vector3(0.0009f, 0.0100f, 0.0026f), "ChromeDark", false, 0.0003f);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "fp_phonescreen"; UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(g, false); q.transform.localPosition = new Vector3(0, 0.0121f, -0.0042f); q.transform.localScale = new Vector3(0.0690f, 0.0875f, 1f);
                q.GetComponent<Renderer>().sharedMaterial = Mat("PhoneScreen"); q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Box(g, "CamBump", new Vector3(0.0215f, 0.0595f, 0.0046f), new Vector3(0.0240f, 0.0280f, 0.0018f), "PlasticBlack", false, 0.0008f);
                foreach (float cy in new[] { 0.0530f, 0.0660f }) Cyl(g, "Lens", new Vector3(0.0215f, cy, 0.0057f), new Vector3(0.0095f, 0.0008f, 0.0095f), "Void", ax);
                Cyl(g, "FlashLed", new Vector3(0.0125f, 0.0600f, 0.0056f), new Vector3(0.0040f, 0.0006f, 0.0040f), "Capron", ax);
                g.localPosition = new Vector3(0, -3f, 0);
            }
            BuildFilmHands();
            foreach (var n in new[] { "fp_coil", "fp_key", "fp_tie", "fp_box1", "fp_box2", "fp_handR", "fp_finger", "fp_driver", "fp_mark" }) Debug.Log("ADM Film: реквизит " + n + " " + (FindIn(_root, n) != null));
        }

        static void AddScreen(Transform parent, Renderer backlight)
        {
            var ds = parent.gameObject.AddComponent<DisplayScreen>();
            ds.machine = _root.GetComponent<AdmMachine>();
            ds.backlight = backlight;
        }

        static void BuildCameraAndUi(GameObject adm)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.fieldOfView = 45f;
            cam.allowMSAA = true;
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

        /// <summary>Скруглённый параллелепипед. radius &lt; 0 — автоматически по наименьшей стороне.</summary>
        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, string mat, bool collider = true, float radius = -1f)
        {
            float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            float r = radius >= 0 ? radius : Mathf.Min(0.004f, 0.22f * min);
            var go = MeshObj(parent, name, AdmMeshKit.RoundedBox(size, r, r < 0.0010f ? 1 : r < 0.0026f ? 2 : 3), pos, Quaternion.identity, mat, false);
            if (collider) { var bc = go.AddComponent<BoxCollider>(); bc.center = Vector3.zero; bc.size = size; }
            return go;
        }

        static GameObject MeshObj(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, string mat, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(mat);
            // коллайдер точно по форме: коробка по габаритам у наклонных панелей выступала вперёд и перекрывала кнопки
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>Наклейка/надпись: плоский квад с текстурой, лицом в −Z локально (если не задан поворот).</summary>
        static GameObject Decal(Transform parent, string name, Vector3 pos, Vector2 size, string tex, Quaternion? rot = null, bool cutout = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = TexMat(tex, cutout);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            // стандартный цилиндр — 20-гранник: на крупных кругах (замок сейфа, ригели, ввод, провод БП) грани видны вплотную
            float dMax = Mathf.Max(size.x, size.z);
            if (dMax >= 0.0095f) go.GetComponent<MeshFilter>().sharedMesh = AdmMeshKit.UnitCyl(dMax >= 0.05f ? 72 : dMax >= 0.02f ? 44 : 30);
            go.GetComponent<Renderer>().sharedMaterial = Mat(mat);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.AddComponent<BoxCollider>();
            // винт с потайной/полукруглой головкой: крестовой шлиц сверху (фото 1 и видео 22.12 — на всех оцинкованных винтах
            // головы и зоны валидатора виден тёмный крест; на рендере сборки 110 винты были белыми точками)
            if (mat == "Zinc" && name.EndsWith("Screw") && name != "BarScrew" && size.x <= 0.012f && size.y <= 0.004f)
            {
                var r = rot ?? Quaternion.identity;
                var top = pos + r * new Vector3(0, size.y / 2f + 0.00008f, 0);
                foreach (var sz in new[] { new Vector3(0.62f * size.x, 0.0003f, 0.13f * size.x), new Vector3(0.13f * size.x, 0.0003f, 0.62f * size.x) })
                {
                    var sl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sl.name = name + "Slot";
                    sl.transform.SetParent(parent, false);
                    sl.transform.localPosition = top; sl.transform.localRotation = r; sl.transform.localScale = sz;
                    sl.GetComponent<Renderer>().sharedMaterial = Mat("Void");
                    UnityEngine.Object.DestroyImmediate(sl.GetComponent<Collider>());
                }
            }
            return go;
        }

        // ================================================================ текстуры и материалы

        const string TexDir = "Assets/ADM/Textures";

        static void ConfigureTextures()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Woman/") || path.Contains("/Collector/")) { ConfigureHiRes(path); continue; }
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                string n = System.IO.Path.GetFileNameWithoutExtension(path);
                bool normal = n.EndsWith("_N"), tiled = normal || n == "T_FloorTile" || n == "T_Wood" || n == "T_Braid";
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                var wrap = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (ti.textureType == type && ti.wrapMode == wrap && ti.anisoLevel == 4) continue;
                ti.textureType = type;
                ti.wrapMode = wrap;
                ti.anisoLevel = 4;
                ti.mipmapEnabled = true;
                ti.alphaIsTransparency = !normal;
                ti.SaveAndReimport();
            }
        }

        /// <summary>
        /// Текстуры фигуры из Meshy — без потери разрешения: 8192 (цвет) / 4096 (нормали, металл-гладкость), мип-карты,
        /// на Android — ASTC 4×4 (наивысшее качество ASTC), на Windows — BC7 (то же качество, 8 бит/пиксель).
        /// </summary>
        static void ConfigureHiRes(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            string n = System.IO.Path.GetFileNameWithoutExtension(path);
            bool normal = n.EndsWith("_N"), data = n.EndsWith("_MS");
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var android = ti.GetPlatformTextureSettings("Android");
            var pc = ti.GetPlatformTextureSettings("Standalone");
            var web = ti.GetPlatformTextureSettings("WebGL");
            if (ti.textureType == type && ti.maxTextureSize == 8192 && android.overridden && android.format == TextureImporterFormat.ASTC_4x4
                && !Film && pc.overridden && pc.format == TextureImporterFormat.BC7 && web.overridden && web.maxTextureSize == 2048) return;
            ti.textureType = type;
            ti.sRGBTexture = !normal && !data;
            ti.alphaSource = data ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            android.overridden = true; android.maxTextureSize = 8192; android.format = TextureImporterFormat.ASTC_4x4;
            android.compressionQuality = 100;
            ti.SetPlatformTextureSettings(android);
            pc.overridden = true; pc.maxTextureSize = Film ? 4096 : 8192; pc.format = Film ? TextureImporterFormat.RGBA32 : TextureImporterFormat.BC7; pc.compressionQuality = 100;
            ti.SetPlatformTextureSettings(pc);   // Windows: BC7 — наивысшее качество сжатия на ПК
            // Браузер: память вкладки и объём загрузки — 2048, DXT (поддерживается всеми настольными браузерами)
            web.overridden = true; web.maxTextureSize = 2048; web.format = normal ? TextureImporterFormat.DXT5 : (data ? TextureImporterFormat.DXT5 : TextureImporterFormat.DXT1);
            web.compressionQuality = 100;
            ti.SetPlatformTextureSettings(web);
            ti.SaveAndReimport();
        }

        /// <summary>
        /// Фигура в комнате (модель заказчика из Meshy «Executive Poise» со скелетом Mixamo и анимацией Walking_Woman):
        /// сетка как у риггинга Meshy (30 000 треугольников), текстуры из GLB байт в байт (цвет 8192², нормали 4096²),
        /// металл-шероховатость переложены в формат Standard. Ходит по соседнему кабинету; по кнопке «Вызвать кассира» встаёт у сейфа (WomanWalker).
        /// </summary>
        static void BuildWoman(Transform room, StringBuilder report) =>
            BuildFigure(room, report, "Woman", "woman", 1.80f, "Woman", "Walking_Woman", false);

        /// <summary>Инкассатор по картинке заказчика (Meshy: image-to-3D, риг Mixamo, ходьба walking_man). Мелкого роста — так задумано.</summary>
        static void BuildCollector(Transform room, StringBuilder report) =>
            BuildFigure(room, report, "Collector", "collector", 1.55f, "Collector", "walking", true);

        static void BuildFigure(Transform room, StringBuilder report, string goName, string model, float height, string tex, string clipKey, bool collector)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ADM/Models/{model}.glb") == null) { report?.Append($"PROBE|scene|модель {model}: нет\n"); return; }
            var g = new GameObject(goName).transform;
            g.SetParent(room, false);
            var w = PlaceModel(model, g, Vector3.zero, Quaternion.identity, height, 1, report);
            if (w == null) return;
            var path = $"{MatDir}/M_{goName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(_shader); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_Color", Color.white);
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}/T_{tex}_Base.png"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}/T_{tex}_N.png"));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}/T_{tex}_MS.png"));
            m.SetFloat("_GlossMapScale", 1f);
            m.EnableKeyword("_METALLICGLOSSMAP");
            EditorUtility.SetDirty(m);
            foreach (var r in w.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }
            // анимация: glTFast импортирует клипы как Mecanim — Animator с контроллером, состояние Walking_Woman
            var clips = new List<AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"Assets/ADM/Models/{model}.glb"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) clips.Add(c);
            foreach (var old in w.GetComponentsInChildren<Animation>()) UnityEngine.Object.DestroyImmediate(old);
            var walk = clips.Find(c => c.name.Contains(clipKey)) ?? clips.Find(c => c.name.IndexOf("walk", StringComparison.OrdinalIgnoreCase) >= 0);
            Animator animr = null;
            if (walk != null)
            {
                string ctrlPath = $"Assets/ADM/Materials/{goName}_Walk.controller";
                AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrlPath, walk);
                animr = w.GetComponent<Animator>() ?? w.AddComponent<Animator>();
                animr.runtimeAnimatorController = ctrl;
                animr.applyRootMotion = false;
                animr.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            var anim = (UnityEngine.Object)animr;
            report?.Append($"PROBE|{model}|клипы: " + string.Join(", ", clips.ConvertAll(c => c.name + (c.legacy ? "(legacy)" : "(mecanim)")))
                           + "; Animation=" + (anim != null) + "\n");
            Adm.WomanWalker walker;
            if (collector)
            {
                var cw = g.gameObject.AddComponent<Adm.CollectorWalker>();
                cw.SetupDefaults();
                cw.machine = UnityEngine.Object.FindAnyObjectByType<Adm.AdmMachine>();
                walker = cw;
            }
            else walker = g.gameObject.AddComponent<Adm.WomanWalker>();
            g.position = walker.path[0];
            { var wf = walker.waitFace - walker.waitSpot; wf.y = 0; if (wf.sqrMagnitude > 1e-6f) g.rotation = Quaternion.LookRotation(wf.normalized); }
            // подошвы на пол уже в сцене: самая низкая точка запечённой сетки → y = 0 (габариты скелетной модели врут)
            var smr = w.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                var bake = new Mesh(); smr.BakeMesh(bake, true);
                var mm = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                float low = float.MaxValue; foreach (var v in bake.vertices) low = Mathf.Min(low, mm.MultiplyPoint3x4(v).y);
                if (Mathf.Abs(low) < 0.5f) w.transform.position -= Vector3.up * low;
                report?.Append($"PROBE|{model}|низ сетки до посадки {low:F3} м\n");
                UnityEngine.Object.DestroyImmediate(bake);
            }
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        static Material TexMat(string tex, bool cutout, float smooth = 0.2f)
        {
            string key = "Tex_" + tex;
            if (Mats.TryGetValue(key, out var m)) return m;
            var path = $"{MatDir}/M_{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(_shader); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_Color", Color.white);
            m.SetTexture("_MainTex", Tex(tex));
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (cutout)
            {
                m.SetFloat("_Mode", 1f); m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else
            {
                m.SetFloat("_Mode", 0f); m.DisableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", ""); m.renderQueue = -1;
            }
            m.SetColor("_EmissionColor", Color.black);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            Mats[key] = m;
            return m;
        }

        static Material Mat(string key)
        {
            if (Mats.TryGetValue(key, out var m)) return m;
            var path = $"{MatDir}/M_{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(_shader); AssetDatabase.CreateAsset(m, path); }
            Color c; float metal = 0f, smooth = 0.35f; Color emit = Color.black;
            string albedo = null, bump = null; float bumpScale = 1f; Vector2 tiling = Vector2.one;
            switch (key)
            {
                case "FirNeedle": c = new Color(0.06f, 0.24f, 0.10f); smooth = 0.18f; bump = "T_PowderCoat_N"; bumpScale = 2.2f; tiling = new Vector2(4, 4); break;
                case "FirDark": c = new Color(0.02f, 0.08f, 0.035f); smooth = 0.1f; break;
                case "Bark": c = new Color(0.26f, 0.17f, 0.10f); smooth = 0.15f; bump = "T_PowderCoat_N"; bumpScale = 2f; break;
                case "SnowFelt": c = new Color(0.96f, 0.96f, 0.97f); smooth = 0.05f; bump = "T_PowderCoat_N"; bumpScale = 1.2f; break;
                case "XmasRed": c = new Color(0.62f, 0.04f, 0.05f); smooth = 0.7f; break;
                case "OrnRed": c = new Color(0.78f, 0.04f, 0.06f); metal = 0.35f; smooth = 0.9f; break;
                case "OrnGold": c = new Color(0.95f, 0.74f, 0.30f); metal = 1f; smooth = 0.85f; break;
                case "OrnSilver": c = new Color(0.86f, 0.87f, 0.91f); metal = 1f; smooth = 0.92f; break;
                case "OrnGreen": c = new Color(0.01f, 0.51f, 0.38f); metal = 0.35f; smooth = 0.9f; break;
                case "OrnBlue": c = new Color(0.10f, 0.25f, 0.78f); metal = 0.35f; smooth = 0.9f; break;
                case "Tinsel": c = new Color(0.98f, 0.80f, 0.36f); metal = 1f; smooth = 0.7f; bump = "T_PowderCoat_N"; bumpScale = 3f; tiling = new Vector2(20, 1); break;
                case "StarGold": c = new Color(1f, 0.82f, 0.36f); metal = 0.8f; smooth = 0.8f; emit = new Color(0.55f, 0.38f, 0.06f); break;
                case "BulbWarm": c = new Color(1f, 0.9f, 0.6f); emit = new Color(1.6f, 1.25f, 0.6f); break;
                case "BulbRed": c = new Color(1f, 0.3f, 0.25f); emit = new Color(1.6f, 0.2f, 0.15f); break;
                case "BulbBlue": c = new Color(0.4f, 0.55f, 1f); emit = new Color(0.25f, 0.45f, 1.8f); break;
                case "BulbYellow": c = new Color(1f, 0.85f, 0.3f); emit = new Color(1.6f, 1.2f, 0.2f); break;
                case "BulbGreen": c = new Color(0.4f, 1f, 0.6f); emit = new Color(0.2f, 1.4f, 0.5f); break;
                case "GiftRibbonGreen": c = new Color(0.01f, 0.50f, 0.38f); smooth = 0.75f; break;
                case "GiftRibbonWhite": c = new Color(0.95f, 0.95f, 0.94f); smooth = 0.75f; metal = 0.2f; break;
                case "Tile": c = Color.white; smooth = 0.55f; albedo = "T_FloorTile"; tiling = new Vector2(1f / 6f, 1f / 6f); break;
                case "Wall": c = new Color(0.86f, 0.86f, 0.84f); smooth = 0.1f; break;
                case "KraftBag": c = new Color(190 / 255f, 156 / 255f, 116 / 255f); smooth = 0.08f; bump = "T_PowderCoat_N"; bumpScale = 0.15f; tiling = new Vector2(3f, 3f); break;
                case "KraftTerm": c = new Color(0.55f, 0.415f, 0.305f); smooth = 0.08f; bump = "T_PowderCoat_N"; bumpScale = 0.15f; tiling = new Vector2(3f, 3f); break;
                case "BrassDark": c = new Color(0.42f, 0.33f, 0.12f); smooth = 0.5f; metal = 0.6f; break;
                case "Cardboard": c = new Color(0.60f, 0.44f, 0.28f); smooth = 0.08f; bump = "T_PowderCoat_N"; bumpScale = 0.35f; tiling = new Vector2(3f, 3f); break;
                case "PackTape": c = new Color(0.70f, 0.55f, 0.36f); smooth = 0.75f; break;
                case "PhoneScreen": c = new Color(0.02f, 0.02f, 0.02f); smooth = 0.6f; emit = new Color(1f, 1f, 1f); break;
                case "Ceiling": c = new Color(0.93f, 0.93f, 0.92f); smooth = 0.05f; break;
                case "Lamp": c = Color.white; emit = new Color(1.4f, 1.38f, 1.32f); break;
                case "WindowPvc": c = new Color(0.93f, 0.93f, 0.92f); smooth = 0.5f; break;
                case "Wood": c = Color.white; albedo = "T_Wood"; smooth = 0.4f; tiling = new Vector2(0.2f, 0.2f); break;
                case "WoodDoor": c = new Color(0.75f, 0.62f, 0.48f); albedo = "T_Wood"; smooth = 0.35f; tiling = new Vector2(0.2f, 0.2f); break;
                case "MetalGrey": c = new Color(0.35f, 0.36f, 0.38f); metal = 0.7f; smooth = 0.5f; break;
                case "ChairFabric": c = new Color(0.07f, 0.075f, 0.085f); smooth = 0.04f; bump = "T_PowderCoat_N"; bumpScale = 1.6f; break;
                case "FrameBlack": c = new Color(0.035f, 0.035f, 0.04f); smooth = 0.45f; bump = "T_PowderCoat_N"; bumpScale = 0.4f; break;
                case "DeskEdge": c = new Color(0.55f, 0.43f, 0.30f); smooth = 0.35f; break;
                case "LanBlue": c = new Color(0.35f, 0.55f, 0.75f); smooth = 0.4f; break;
                case "Skirting": c = new Color(0.55f, 0.53f, 0.50f); smooth = 0.3f; break;
                case "Steel": c = new Color(0.024f, 0.024f, 0.027f); metal = 0.5f; smooth = 0.5f; bump = "T_Hammer_N"; bumpScale = 0.3f; break;   // сейф, крышка, лотки: чёрная полуматовая шагрень (фото v5 спереди и сверху; на рендере была серой «наждачкой»)
                case "LidCoat": c = new Color(0.024f, 0.024f, 0.027f); metal = 0.5f; smooth = 0.64f; bump = "T_Hammer_N"; bumpScale = 0.28f; break;   // крышка головы: чёрная шагрень (фото v5_top_view)
                case "SteelInner": c = new Color(0.04f, 0.04f, 0.045f); smooth = 0.25f; bump = "T_PowderCoat_N"; bumpScale = 0.6f; break;
                // молотковая порошковая эмаль рамы и стенок головы (фото сверху 22.12): лунки 2–5 мм, блеск на гребнях
                case "SteelHammer": c = new Color(0.020f, 0.020f, 0.022f); metal = 0.6f; smooth = 0.76f; bump = "T_Hammer_N"; bumpScale = 0.36f; break;   // фото/видео 22.12: глянцевая чёрная, мелкие лунки ≈1,5–2 мм (make_hammer.py)
                case "PocketShade": c = new Color(1f, 1f, 1f, 0.998f); albedo = "T_PocketShade"; smooth = 0.1f; break;   // тень под рукояткой: чёрная с нарастающей плотностью
                case "BlackSheet": c = new Color(0.022f, 0.022f, 0.026f); smooth = 0.42f; bump = "T_PowderCoat_N"; bumpScale = 0.25f; break;   // гладкий чёрный лист без молотковой фактуры
                case "SteelInSafe": c = new Color(0.030f, 0.030f, 0.034f); smooth = 0.16f; bump = "T_Hammer_N"; bumpScale = 0.3f; break;   // внутри сейфа: комната там не отражается
                case "SteelSatin": c = new Color(0.05f, 0.05f, 0.055f); smooth = 0.55f; break;
                case "Panel": c = new Color(0.585f, 0.607f, 0.646f); smooth = 0.28f; bump = "T_PowderCoat_N"; bumpScale = 0.15f; tiling = new Vector2(3, 3); break;
                case "PanelTray": c = new Color(0.575f, 0.602f, 0.646f); smooth = 0.3f; break;
                case "PanelLight": c = new Color(0.78f, 0.80f, 0.83f); smooth = 0.3f; break;
                case "PanelDark": c = new Color(0.42f, 0.45f, 0.50f); break;
                case "PlasticDark": c = new Color(0.10f, 0.10f, 0.11f); smooth = 0.3f; break;
                case "PlasticBlack": c = new Color(0.03f, 0.03f, 0.035f); smooth = 0.4f; break;
                case "ChainGrey": c = new Color(0.027f, 0.027f, 0.028f); smooth = 0.34f; break;     // звенья YChcn — тёмно-серый пластик
                case "Fr4": c = new Color(0.27f, 0.245f, 0.19f); smooth = 0.25f; break;              // торец и кайма платы без маски
                case "Cream": c = new Color(0.88f, 0.85f, 0.75f); smooth = 0.3f; break;             // кабель DF-PI-06
                case "TapeYellow": c = new Color(0.93f, 0.86f, 0.42f); smooth = 0.35f; break;        // лента трансформатора, плёночные конденсаторы
                case "WireYellow": c = new Color(0.95f, 0.82f, 0.03f); smooth = 0.45f; break;
                case "WireYGDark": c = new Color(0.34f, 0.38f, 0.06f); smooth = 0.45f; break;
                case "WireYG": c = new Color(0.40f, 0.62f, 0.12f); smooth = 0.45f; break;
                case "WireMaroon": c = new Color(0.15f, 0.065f, 0.05f); smooth = 0.45f; break;   // коричневый в коробе УЗО — почти бордовый (фото 1)
                case "WireBrown": c = new Color(0.36f, 0.22f, 0.12f); smooth = 0.45f; break;
                case "PlasticClear": c = new Color(0.75f, 0.78f, 0.8f); smooth = 0.85f; break;
                case "ValidatorBlack": c = new Color(0.285f, 0.291f, 0.307f); smooth = 0.3f; bump = "T_PowderCoat_N"; bumpScale = 0.45f; tiling = new Vector2(2, 2); break;   // видео 22.12: корпус валидатора светлее молотковых стенок; фото 1 — мелкая зернистая фактура
                case "TapeLime": c = new Color(0.80f, 0.83f, 0.42f); smooth = 0.35f; break;
                case "PlasticSlateDark": c = new Color(0.075f, 0.080f, 0.082f); smooth = 0.6f; break;
                case "PlasticSlate": c = new Color(0.150f, 0.158f, 0.178f); smooth = 0.45f; break;   // глянцевая вставка языка крышки
                case "GreenDark": c = new Color(0.05f, 0.42f, 0.22f); smooth = 0.3f; break;
                case "BagFabric": c = new Color(0.05f, 0.05f, 0.055f); smooth = 0.1f; break;
                case "GreyLip": c = new Color(0.56f, 0.57f, 0.6f); smooth = 0.3f; break;
                case "CisGlass": c = new Color(0.62f, 0.66f, 0.7f); smooth = 0.85f; break;
                case "TermBody": c = new Color(0.17f, 0.18f, 0.19f); smooth = 0.45f; break;
                // iCT220 (видео 26.12): тёмно-серый корпус, чёрный глянец, светящиеся кромки клавиш, серебристые F1–F4
                case "IctBody": c = new Color(0.105f, 0.112f, 0.128f); smooth = 0.52f; break;
                // реквизит видеоинструкции
                case "FilmNail": c = new Color(0.90f, 0.70f, 0.64f); smooth = 0.55f; break;
                case "FilmSleeve": c = new Color(0.055f, 0.095f, 0.20f); smooth = 0.10f; bump = "T_PowderCoat_N"; bumpScale = 0.8f; tiling = new Vector2(3, 3); break;
                case "FilmOrange": c = new Color(0.90f, 0.33f, 0.04f); smooth = 0.55f; break;
                case "FilmMark": c = new Color(1f, 0.45f, 0.05f); smooth = 0.3f; emit = new Color(1.7f, 0.62f, 0.05f); break;
                case "IctGloss": c = new Color(0.022f, 0.022f, 0.026f); smooth = 0.86f; break;
                case "IctTear": c = new Color(0.62f, 0.64f, 0.66f); metal = 0.4f; smooth = 0.85f; break;
                case "IctGlow": c = new Color(0.60f, 0.64f, 0.80f); smooth = 0.5f; emit = new Color(0.46f, 0.50f, 0.68f); break;
                case "IctGlowC": c = new Color(0.62f, 0.60f, 0.58f); smooth = 0.6f; emit = new Color(0.30f, 0.29f, 0.28f); break;
                case "IctSilver": c = new Color(0.58f, 0.60f, 0.63f); smooth = 0.55f; emit = new Color(0.10f, 0.105f, 0.115f); break;
                case "IctSilverLt": c = new Color(0.68f, 0.70f, 0.73f); smooth = 0.55f; emit = new Color(0.13f, 0.135f, 0.145f); break;
                case "IctMark": c = new Color(0.04f, 0.042f, 0.05f); smooth = 0.4f; break;
                case "Paper": c = new Color(0.95f, 0.95f, 0.93f); smooth = 0.1f; break;
                case "Chrome": c = new Color(0.9f, 0.9f, 0.92f); metal = 1f; smooth = 0.92f; break;
                case "RailGroove": c = new Color(0.055f, 0.065f, 0.080f); smooth = 0.5f; break;
                case "RailChrome": c = new Color(0.74f, 0.76f, 0.77f); metal = 0.55f; smooth = 0.74f; break;   // салазки: цинк, под лампой почти белые (видео 14,5 с, v5_top_zones_full_out)
                case "KeySilver": c = new Color(0.78f, 0.79f, 0.81f); metal = 0.35f; smooth = 0.45f; break;
                // хром ригелей: тёмное альбедо металла, иначе кубокарта светлой комнаты делает их белыми
                case "RigelFace": c = new Color(0.80f, 0.81f, 0.83f); metal = 0.45f; smooth = 0.80f; break;
                case "HeadTop": c = new Color(0.180f, 0.180f, 0.183f); smooth = 0.42f; bump = "T_Hammer_N"; bumpScale = 0.30f; break;   // отбортовки, поперечина, плита валидатора сверху: на всех кадрах тёмно-серые (50–65 из 255), а не чёрные
                case "TrayHammer": c = new Color(0.024f, 0.024f, 0.027f); metal = 0.2f; smooth = 0.55f; bump = "T_Hammer_N"; bumpScale = 0.34f; break;   // дно сервисной зоны: чёрное, искры редкие (v5_top_zones_full_out)
                case "LidTab": c = new Color(0.030f, 0.030f, 0.033f); smooth = 0.34f; break;   // отгиб крышки: та же краска, без рельефа — на узком сгибе рельеф давал рябь
                case "ScrewZinc": c = new Color(0.76f, 0.77f, 0.78f); metal = 0.35f; smooth = 0.55f; break;
                case "UpsTopPlain": c = new Color(0.440f, 0.447f, 0.475f); smooth = 0.25f; break;   // цвет крышки ИБП между отверстиями
                case "HammerDark": c = new Color(0.030f, 0.030f, 0.034f); metal = 0.35f; smooth = 0.62f; bump = "T_Hammer_N"; bumpScale = 0.55f; break;   // молотковая краска внутри: чёрная, с искрами от лампы
                case "HammerMid": c = new Color(0.130f, 0.132f, 0.138f); smooth = 0.62f; bump = "T_Hammer_N"; bumpScale = 0.8f; break;   // молотковая в полутени: полка у БП, планка у ИБП
                case "BarHammer": c = new Color(0.225f, 0.227f, 0.234f); smooth = 0.52f; bump = "T_Hammer_N"; bumpScale = 0.75f; break;   // передняя поперечина: на видео светлая, с видной молотковой фактурой
                case "HammerLit": c = new Color(0.250f, 0.253f, 0.262f); smooth = 0.62f; bump = "T_Hammer_N"; bumpScale = 1.0f; break;   // молотковые полосы, на которые попадает лампа: на фото и видео почти белые от искр
                case "RailStop": c = new Color(0.74f, 0.80f, 0.76f); smooth = 0.4f; break;   // пластиковый упор в торце рельса — белый с зеленоватым отливом
                case "RailWeb": c = new Color(0.085f, 0.095f, 0.093f); metal = 0f; smooth = 0.25f; break;   // стенка рельса между полками: в тени
                case "UzoBlue": c = new Color(0.07f, 0.36f, 0.86f); smooth = 0.5f; break;
                case "ShelfBlack": c = new Color(0.030f, 0.030f, 0.032f); metal = 0f; smooth = 0.06f; break;   // гладкие чёрные листы: на всех кадрах сплошная чернота
                case "ChainMid": c = new Color(0.020f, 0.0203f, 0.0212f); smooth = 0.10f; break;   // нижняя пластина звена в щели у соседа
                case "ChainDark": c = new Color(0.030f, 0.030f, 0.032f); smooth = 0.05f; break;   // бока и низ звеньев в тени
                case "EdgeGlintDark": c = new Color(0.13f, 0.132f, 0.137f); metal = 0.2f; smooth = 0.45f; break;   // кромка отверстия в дне
                case "EdgeGlint": c = new Color(0.40f, 0.41f, 0.43f); metal = 0.2f; smooth = 0.55f; break;   // блик на сгибе листа
                case "FoldGlint": c = new Color(0.52f, 0.53f, 0.55f); metal = 0.2f; smooth = 0.6f; bump = "T_Hammer_N"; bumpScale = 0.9f; break;   // блик на молотковом сгибе
                case "HeadFloor": c = new Color(0.058f, 0.058f, 0.060f); metal = 0.3f; smooth = 0.68f; bump = "T_Hammer_N"; bumpScale = 0.34f; break;
                case "CableBlack": c = new Color(0.042f, 0.042f, 0.045f); smooth = 0.22f; break;
                case "CableGrey": c = new Color(0.20f, 0.205f, 0.21f); smooth = 0.25f; break;   // тонкие чёрные кабели у MagicBox: на всех кадрах светлые от блика
                case "HeadInside": c = new Color(0.020f, 0.020f, 0.022f); metal = 0.75f; smooth = 0.20f; bump = "T_Hammer_N"; bumpScale = 0.30f; break;   // вертикальные стенки внутри головы: на всех снимках чёрные
                case "DoorCoat": c = new Color(0.022f, 0.022f, 0.025f); metal = 0.5f; smooth = 0.66f; bump = "T_Hammer_N"; bumpScale = 0.20f; tiling = new Vector2(1.9f, 1.9f); break;   // кожух двери: глянцевая, шагрень мелкая и слабая (safe_door_bolts)
                case "RigelChrome": c = Color.white; albedo = "T_ChromeBand"; metal = 0.95f; smooth = 0.88f; break;   // хром: полосы отражений по окружности
                case "ChromeDark": c = new Color(0.27f, 0.28f, 0.29f); metal = 1f; smooth = 0.86f; break;
                case "LockFaceChrome": c = new Color(0.58f, 0.59f, 0.585f); metal = 1f; smooth = 0.88f; break;   // лицо замка сервисной зоны
                case "LockChrome": c = new Color(0.72f, 0.69f, 0.64f); metal = 1f; smooth = 0.72f; break;   // сатинированный никель, тёплый (фото v5)
                case "Zinc": c = new Color(0.60f, 0.61f, 0.63f); metal = 0.9f; smooth = 0.6f; break;
                case "BoltBright": c = new Color(0.86f, 0.87f, 0.88f); metal = 0.1f; smooth = 0.5f; break;   // заклёпки и головки под светом — почти белые на всех кадрах
                case "BoltDull": c = new Color(0.42f, 0.42f, 0.42f); metal = 0.7f; smooth = 0.40f; break;   // потускневшие болты в дне
                case "ConduitBlack": c = new Color(0.020f, 0.020f, 0.022f); smooth = 0.34f; break;
                case "PlasticGloss": c = new Color(0.018f, 0.018f, 0.022f); smooth = 0.82f; break;
                case "LedOffG": c = new Color(0.10f, 0.46f, 0.25f); smooth = 0.6f; break;     // линзы индикаторов замка: цвет по фото из сервисной инструкции
                case "LedOffR": c = new Color(0.68f, 0.17f, 0.23f); smooth = 0.6f; break;
                case "PlateBlue": c = new Color(0.225f, 0.258f, 0.298f); smooth = 0.4f; break;   // планка передней опоры рельса: серо-синяя
                case "SteelMatte": c = new Color(0.15f, 0.147f, 0.142f); smooth = 0.28f; bump = "T_Hammer_N"; bumpScale = 0.15f; break;   // рамка за валидатором: матовая (видео 2 с)
                case "SpringSteel": c = new Color(0.34f, 0.31f, 0.26f); metal = 0.9f; smooth = 0.6f; break;
                case "Capron": c = new Color(0.90f, 0.905f, 0.90f); smooth = 0.45f; break;
                case "WirePink": c = new Color(0.72f, 0.42f, 0.52f); smooth = 0.4f; break;
                case "TermGrey": c = new Color(0.42f, 0.44f, 0.46f); smooth = 0.35f; break;
                case "Concrete": c = new Color(0.60f, 0.57f, 0.52f); smooth = 0.05f; break;   // пол под сейфом в отверстиях анкеров
                case "Void": c = new Color(0.004f, 0.004f, 0.005f); smooth = 0.05f; break;   // тёмные проёмы (окно рамки, щели каретки)
                case "NylonGrey": c = new Color(0.36f, 0.375f, 0.40f); smooth = 0.45f; break;   // полупрозрачный нейлон на чёрном
                case "Beige": c = new Color(0.62f, 0.57f, 0.46f); break;
                case "Rail": c = new Color(0.72f, 0.73f, 0.74f); metal = 0.9f; smooth = 0.7f; break;
                case "Rubber": c = new Color(0.04f, 0.04f, 0.04f); smooth = 0.1f; break;
                case "BagPlastic": c = new Color(0.165f, 0.165f, 0.165f); smooth = 0.42f; break;      // рама мешка: тёмно-серый сатиновый пластик
                case "BagGreen": c = new Color(0.07f, 0.50f, 0.31f); smooth = 0.42f; break;
                case "BagGreenDark": c = new Color(0.045f, 0.40f, 0.24f); smooth = 0.42f; break;
                case "SealBlue": c = new Color(17 / 255f, 92 / 255f, 178 / 255f); smooth = 0.55f; break;
                case "SealRed": c = new Color(0.86f, 0.07f, 0.08f); smooth = 0.6f; break;
                case "BagRedDark": c = new Color(0.46f, 0.04f, 0.05f); smooth = 0.4f; break;
                case "BagRed": c = new Color(0.66f, 0.10f, 0.12f); smooth = 0.42f; break;
                case "BagCloth": c = new Color(0.128f, 0.126f, 0.135f); smooth = 0.14f; bump = "T_Cloth_N"; bumpScale = 0.8f; tiling = new Vector2(5.5f, 5.5f); break;
                case "BagPiping": c = new Color(0.030f, 0.030f, 0.034f); smooth = 0.62f; break;   // чёрный глянцевый кант
                case "BagWeb": c = new Color(0.115f, 0.117f, 0.095f); smooth = 0.12f; bump = "T_Cloth_N"; bumpScale = 1.1f; tiling = new Vector2(4, 4); break;
                case "BagFilm": c = new Color(0.42f, 0.42f, 0.44f, 0.38f); smooth = 0.94f; bump = "T_Hammer_N"; bumpScale = 2.2f; tiling = new Vector2(0.05f, 0.05f); break;
                case "BracketHammer": c = new Color(0.47f, 0.465f, 0.445f); smooth = 0.42f; bump = "T_Hammer_N"; bumpScale = 0.5f; break;   // светло-серая молотковая эмаль направляющей (фото 26.12)
                case "BracketMid": c = new Color(0.40f, 0.395f, 0.38f); smooth = 0.30f; break;
                case "BracketShade": c = new Color(0.085f, 0.083f, 0.080f); smooth = 0.20f; break;
                case "BagGreenShade": c = new Color(0.020f, 0.185f, 0.110f); smooth = 0.08f; break;
                case "HoleDull": c = new Color(0.10f, 0.10f, 0.095f); smooth = 0.2f; break;
                case "BagShade": c = new Color(0.022f, 0.022f, 0.024f); smooth = 0.10f; break;
                case "BagRedDeep": c = new Color(0.40f, 0.060f, 0.070f); smooth = 0.30f; break;   // красная планка в глубине окна, в тени
                case "LatchRed": c = new Color(0.80f, 0.115f, 0.125f); smooth = 0.42f; break;
                case "LatchLine": c = new Color(0.60f, 0.070f, 0.080f); smooth = 0.40f; break;
                case "BracketBeige": c = new Color(0.84f, 0.82f, 0.77f); smooth = 0.35f; break;
                case "Braid": c = new Color(0.115f, 0.115f, 0.125f); smooth = 0.22f; albedo = "T_Braid"; bump = "T_Braid_N"; bumpScale = 0.9f; tiling = new Vector2(5f, 11f); break;
                case "Cloth": c = new Color(0.05f, 0.05f, 0.06f); smooth = 0.05f; bump = "T_PowderCoat_N"; bumpScale = 1.5f; break;
                case "Green": c = new Color(0.12f, 0.62f, 0.25f); smooth = 0.4f; break;
                case "RubberFoot": c = new Color(0.62f, 0.71f, 0.76f); smooth = 0.45f; break;   // ножки терминала: голубоватая полупрозрачная резина (T-07004)
                case "IctGrip": c = new Color(0.012f, 0.012f, 0.014f); smooth = 0.85f; break;
                case "GearGreen": c = new Color(0.13f, 0.66f, 0.34f); smooth = 0.45f; break;   // зелёная шестерня обгонной муфты (v5_pedestal_gears_side, ЗИП T-07002)
                case "PcbTeal": c = new Color(0.16f, 0.46f, 0.42f); smooth = 0.35f; break;   // платы датчика каретки (T-06264, T-06784)
                case "WireRedDk": c = new Color(0.46f, 0.045f, 0.04f); smooth = 0.45f; break;
                case "WireGreenDk": c = new Color(0.03f, 0.24f, 0.15f); smooth = 0.45f; break;
                case "Red": c = new Color(0.82f, 0.12f, 0.10f); smooth = 0.4f; break;
                case "Orange": c = new Color(0.95f, 0.55f, 0.15f); break;
                case "Yellow": c = new Color(0.95f, 0.80f, 0.10f); emit = new Color(0.4f, 0.3f, 0f); break;
                case "LedAmber": c = new Color(1f, 0.82f, 0.55f); emit = new Color(1.0f, 0.62f, 0.25f); break;
                case "LedRedOff": c = new Color(0.45f, 0.05f, 0.05f); smooth = 0.6f; emit = new Color(0.10f, 0.01f, 0.01f); break;
                case "LedGreen": c = new Color(0.2f, 0.95f, 0.3f); emit = new Color(0.1f, 0.8f, 0.2f); break;
                case "Cyan": c = new Color(0.30f, 0.75f, 0.90f); break;
                case "Blue": c = new Color(0.15f, 0.35f, 0.80f); break;
                case "White": c = new Color(0.92f, 0.92f, 0.92f); smooth = 0.3f; break;
                case "KeyLit": c = new Color(0.95f, 0.93f, 0.94f); smooth = 0.35f; emit = new Color(0.28f, 0.25f, 0.27f); break;
                case "WireOrange": c = new Color(0.90f, 0.36f, 0.10f); smooth = 0.45f; break;
                case "WireTeal": c = new Color(0.03f, 0.30f, 0.27f); smooth = 0.45f; break;
                case "PcbTan": c = new Color(0.62f, 0.52f, 0.30f); smooth = 0.35f; break;   // гетинакс платы БП (каталог T-06175)
                case "LugRed": c = new Color(0.80f, 0.17f, 0.26f); smooth = 0.55f; break;
                case "AmberClear": c = new Color(1f, 0.76f, 0.24f, 0.22f); smooth = 0.90f; break;   // прозрачная янтарная шторка клеммника БП
                case "AmberEdge": c = new Color(0.90f, 0.50f, 0.10f, 0.62f); smooth = 0.8f; break;
                case "Brass": c = new Color(0.78f, 0.62f, 0.32f); metal = 0.9f; smooth = 0.55f; break;
                case "WirePurple": c = new Color(0.42f, 0.25f, 0.55f); smooth = 0.4f; break;
                case "WireGrey": c = new Color(0.55f, 0.56f, 0.58f); smooth = 0.4f; break;
                case "UpsButton": c = new Color(0.215f, 0.218f, 0.232f); smooth = 0.62f; break;
                case "UpsSide": c = new Color(0.058f, 0.060f, 0.064f); smooth = 0.12f; break;   // бока ИБП в тени — почти чёрные (видео 2 с, фото v5)
                case "UpsBlack": c = new Color(0.440f, 0.447f, 0.472f); smooth = 0.30f; break;
                case "Mesh": c = new Color(0.70f, 0.71f, 0.72f); metal = 0.7f; smooth = 0.45f; break;
                case "PcbPurple": c = new Color(0.30f, 0.13f, 0.42f); smooth = 0.6f; break;
                case "PcbBlack": c = new Color(0.050f, 0.051f, 0.056f); smooth = 0.10f; break;
                case "PcbGreen": c = new Color(0.10f, 0.45f, 0.20f); break;
                case "PcbDark": c = new Color(0.035f, 0.09f, 0.05f); smooth = 0.35f; break;
                case "Hologram": c = new Color(0.55f, 0.75f, 0.25f); metal = 0.6f; smooth = 0.8f; break;
                case "Screen": c = Color.white; emit = new Color(0.22f, 0.22f, 0.22f); smooth = 0.15f; break;
                default: c = Color.gray; break;
            }
            if (c.a < 0.999f)
            {   // прозрачный пластик
                m.SetFloat("_Mode", 3f); m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            m.SetColor("_Color", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Glossiness", smooth);
            m.SetTexture("_MainTex", albedo != null ? Tex(albedo) : null);
            m.SetTextureScale("_MainTex", tiling);
            if (bump != null)
            {
                m.SetTexture("_BumpMap", Tex(bump)); m.SetFloat("_BumpScale", bumpScale); m.EnableKeyword("_NORMALMAP");
            }
            else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            {
                float shade = key switch { "SteelHammer" => 0.66f, "HammerLit" => 0.35f, "HammerMid" => 0.45f, "BarHammer" => 0.25f, "UpsSide" => 0.4f, "RailWeb" => 0.5f, "PlasticBlack" => 0.30f, "PlasticGloss" => 0.5f, "HeadInside" => 0.85f, "HammerDark" => 0.80f, "ShelfBlack" => 0.88f, "ChainDark" => 0.80f, "ChainGrey" => 0.30f, "HeadFloor" => 0.35f, "HeadTop" => 0.25f, "CableBlack" => 0.4f, "SteelMatte" => 0.5f, "BlackSheet" => 0.6f, "DoorCoat" => 0.35f, "SteelInSafe" => 0.4f, "ValidatorBlack" => 0.25f, "PcbBlack" => 0.5f, "UpsBlack" => 0.40f, "PcbPurple" => 0.2f, "Void" => 1f, _ => 0f };
                m.SetTexture("_OcclusionMap", shade > 0f ? Tex("T_Black") : null); m.SetFloat("_OcclusionStrength", shade);
                bool flat = key == "Void", dull = flat || key == "ShelfBlack" || key == "ChainDark" || key == "PcbBlack" || key == "CableBlack" || key == "CableGrey" || key == "RailWeb" || key == "UpsSide"; m.SetFloat("_GlossyReflections", dull ? 0f : 1f); m.SetFloat("_SpecularHighlights", flat ? 0f : 1f);   // тёмный проём не блестит
                if (dull) m.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); else m.DisableKeyword("_GLOSSYREFLECTIONS_OFF");
                if (flat) m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); else m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emit);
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
