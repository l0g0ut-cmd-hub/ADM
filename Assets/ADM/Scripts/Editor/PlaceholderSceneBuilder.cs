using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Этап 0: собирает сцену с помещением и машиной-заглушкой из примитивов,
    /// а также демо-данные (узлы, процедуры, неисправности).
    /// ВСЕ размеры, узлы и коды здесь — ЗАГЛУШКИ до получения документации.
    /// Подтверждено только: высота АДМ до 68 см (moniron.com).
    /// </summary>
    public static class PlaceholderSceneBuilder
    {
        const string Root = "Assets/ADM";
        const string DemoData = Root + "/Data/Demo";
        const string MatDir = Root + "/Materials";
        public const string ScenePath = Root + "/Scenes/Main.unity";

        // Габариты (м). H — по данным производителя, W и D — заглушки.
        const float H = 0.68f, W = 0.45f, D = 0.55f;
        const float SafeTop = 0.38f; // граница сейфа и сервисного блока (заглушка)
        const float T = 0.012f;      // толщина стенки (заглушка)

        static Shader _shader;
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, ComponentDefinition> Defs = new Dictionary<string, ComponentDefinition>();

        [MenuItem("ADM/Build Placeholder Scene", priority = 10)]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Mats.Clear(); Defs.Clear();

            EnsureFolder(Root + "/Data"); EnsureFolder(MatDir); EnsureFolder(Root + "/Scenes");
            AssetDatabase.DeleteAsset(DemoData);
            EnsureFolder(DemoData);

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _shader = temp.GetComponent<Renderer>().sharedMaterial.shader;
            UnityEngine.Object.DestroyImmediate(temp);

            CreateDefinitions();
            var faults = CreateFaults();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildRoom();
            var adm = BuildMachine();

            var fm = adm.GetComponent<FaultManager>();
            fm.catalog.AddRange(faults);

            BuildCameraAndUi(adm);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AddSceneToBuild();
            Debug.Log("[ADM] Сцена-заглушка собрана: " + ScenePath);
        }

        // ---------------- Данные ----------------

        static void CreateDefinitions()
        {
            Def("power_switch", "Выключатель питания (заглушка)", AdmZone.External, d => { });
            Def("controller", "Плата управления (заглушка)", AdmZone.Service, d => { });
            Def("display", "Дисплей (заглушка)", AdmZone.Operator, d => { });
            Def("service_door", "Дверь сервисного блока (заглушка)", AdmZone.Service, d =>
            {
                d.openable = true; d.lockable = true;
            });
            Def("validator", "Валидатор Moniron DS (заглушка)", AdmZone.Service, d =>
            {
                d.removable = true; d.cleanable = true; d.requiresPowerOff = true;
                d.requiresOpen.Add("service_door");
                d.connectors.Add("power"); d.connectors.Add("data");
            });
            Def("transport_path", "Тракт транспортировки банкнот (заглушка)", AdmZone.Service, d =>
            {
                d.cleanable = true;
                d.requiresOpen.Add("service_door");
                d.requiresRemoved.Add("validator");
            });
            Def("safe_door", "Дверь сейфа (заглушка)", AdmZone.Safe, d =>
            {
                d.openable = true; d.lockable = true;
            });
            Def("cassette", "Кассета (заглушка)", AdmZone.Safe, d =>
            {
                d.removable = true;
                d.requiresOpen.Add("safe_door");
            });
        }

        static void Def(string id, string name, AdmZone zone, Action<ComponentDefinition> cfg)
        {
            var d = ScriptableObject.CreateInstance<ComponentDefinition>();
            d.id = id; d.displayName = name; d.zone = zone;
            d.sourceRef = "ЗАГЛУШКА — заменить по сервисной документации";
            cfg(d);
            AssetDatabase.CreateAsset(d, $"{DemoData}/CMP_{id}.asset");
            Defs[id] = d;
        }

        static List<FaultDefinition> CreateFaults()
        {
            var list = new List<FaultDefinition>();

            list.Add(Fault("demo_jam", "DEMO-1", "Замятие банкноты", "Замятие банкноты в тракте",
                new[] { Cond("transport_path", ComponentCondition.Jammed) },
                new[] { Cond("transport_path", ComponentCondition.Ok) },
                Proc("demo_jam", "Устранение замятия",
                    S(ActionType.PowerOff, "power_switch", "Выключите питание АДМ"),
                    S(ActionType.Unlock, "service_door", "Откройте замок сервисной двери"),
                    S(ActionType.Open, "service_door", "Откройте сервисную дверь"),
                    S(ActionType.Disconnect, "validator", "Отключите разъёмы валидатора"),
                    S(ActionType.Remove, "validator", "Извлеките валидатор"),
                    S(ActionType.ClearJam, "transport_path", "Извлеките замятую банкноту из тракта"),
                    S(ActionType.Install, "validator", "Установите валидатор"),
                    S(ActionType.Connect, "validator", "Подключите разъёмы валидатора"),
                    S(ActionType.Close, "service_door", "Закройте сервисную дверь"),
                    S(ActionType.Lock, "service_door", "Заприте сервисную дверь"),
                    S(ActionType.PowerOn, "power_switch", "Включите питание, дождитесь самотеста"))));

            list.Add(Fault("demo_dirty", "DEMO-2", "Ошибка датчиков", "Загрязнение датчиков валидатора",
                new[] { Cond("validator", ComponentCondition.Dirty) },
                new[] { Cond("validator", ComponentCondition.Ok) },
                Proc("demo_dirty", "Чистка датчиков валидатора",
                    S(ActionType.PowerOff, "power_switch", "Выключите питание АДМ"),
                    S(ActionType.Unlock, "service_door", "Откройте замок сервисной двери"),
                    S(ActionType.Open, "service_door", "Откройте сервисную дверь"),
                    S(ActionType.Clean, "validator", "Очистите датчики валидатора"),
                    S(ActionType.Close, "service_door", "Закройте сервисную дверь"),
                    S(ActionType.Lock, "service_door", "Заприте сервисную дверь"),
                    S(ActionType.PowerOn, "power_switch", "Включите питание, дождитесь самотеста"))));

            var missing = new ComponentStateSpec { componentId = "cassette", setCondition = false, setInstalled = true, installed = false };
            var present = new ComponentStateSpec { componentId = "cassette", setCondition = false, setInstalled = true, installed = true };
            list.Add(Fault("demo_cassette", "DEMO-3", "Нет кассеты", "Кассета не установлена",
                new[] { missing }, new[] { present },
                Proc("demo_cassette", "Установка кассеты",
                    S(ActionType.Unlock, "safe_door", "Откройте замок сейфа"),
                    S(ActionType.Open, "safe_door", "Откройте дверь сейфа"),
                    S(ActionType.Install, "cassette", "Установите кассету"),
                    S(ActionType.Close, "safe_door", "Закройте дверь сейфа"),
                    S(ActionType.Lock, "safe_door", "Заприте сейф"),
                    S(ActionType.Test, "controller", "Запустите самотест"))));

            return list;
        }

        static FaultDefinition Fault(string id, string code, string text, string title,
            ComponentStateSpec[] effects, ComponentStateSpec[] resolved, ProcedureDefinition proc)
        {
            var f = ScriptableObject.CreateInstance<FaultDefinition>();
            f.id = id; f.displayCode = code; f.displayText = text; f.title = title;
            f.effects.AddRange(effects);
            f.resolvedWhen.AddRange(resolved);
            f.procedure = proc;
            f.sourceRef = "ДЕМО — не является реальной неисправностью ADM 6";
            AssetDatabase.CreateAsset(f, $"{DemoData}/FLT_{id}.asset");
            return f;
        }

        static ComponentStateSpec Cond(string id, ComponentCondition c) =>
            new ComponentStateSpec { componentId = id, setCondition = true, condition = c };

        static ProcedureStep S(ActionType a, string id, string text) =>
            new ProcedureStep { action = a, componentId = id, instruction = text };

        static ProcedureDefinition Proc(string id, string title, params ProcedureStep[] steps)
        {
            var p = ScriptableObject.CreateInstance<ProcedureDefinition>();
            p.id = id; p.title = title;
            p.steps.AddRange(steps);
            p.sourceRef = "ДЕМО";
            AssetDatabase.CreateAsset(p, $"{DemoData}/PRC_{id}.asset");
            return p;
        }

        // ---------------- Сцена ----------------

        static void BuildRoom()
        {
            var room = new GameObject("Room");
            Box("Floor", room.transform, new Vector3(0, -0.05f, 0), new Vector3(5, 0.1f, 5), "Floor", false);
            Box("Wall_N", room.transform, new Vector3(0, 1.5f, 2.5f), new Vector3(5, 3, 0.1f), "Wall", false);
            Box("Wall_S", room.transform, new Vector3(0, 1.5f, -2.5f), new Vector3(5, 3, 0.1f), "Wall", false);
            Box("Wall_E", room.transform, new Vector3(2.5f, 1.5f, 0), new Vector3(0.1f, 3, 5), "Wall", false);
            Box("Wall_W", room.transform, new Vector3(-2.5f, 1.5f, 0), new Vector3(0.1f, 3, 5), "Wall", false);

            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);

            var fill = new GameObject("Fill Light").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 6; fill.intensity = 0.8f;
            fill.transform.position = new Vector3(-0.8f, 2.2f, -1.2f);
        }

        static GameObject BuildMachine()
        {
            var adm = new GameObject("ADM6");
            adm.transform.position = new Vector3(0, 0, 0.8f);
            var machine = adm.AddComponent<AdmMachine>();
            var fm = adm.AddComponent<FaultManager>();
            machine.faults = fm; fm.machine = machine;
            var runner = adm.AddComponent<ProcedureRunner>();
            var session = adm.AddComponent<TrainingSession>();
            session.machine = machine; session.faults = fm; session.runner = runner;

            var a = adm.transform;
            float hw = W / 2, hd = D / 2;

            // Корпус: оболочка без передней стенки, разделитель сейфа и сервисного блока
            var body = new GameObject("Body").transform; body.SetParent(a, false);
            Box("Left", body, new Vector3(-hw + T / 2, H / 2, 0), new Vector3(T, H, D), "Body");
            Box("Right", body, new Vector3(hw - T / 2, H / 2, 0), new Vector3(T, H, D), "Body");
            Box("Back", body, new Vector3(0, H / 2, hd - T / 2), new Vector3(W, H, T), "Body");
            Box("Bottom", body, new Vector3(0, T / 2, 0), new Vector3(W, T, D), "Body");
            Box("Top", body, new Vector3(0, H - T / 2, 0), new Vector3(W, T, D), "Body");
            Box("SafeDivider", body, new Vector3(0, SafeTop, 0), new Vector3(W - 2 * T, 0.02f, D - T), "Body");

            // Двери: точка вращения на левой кромке
            Door("service_door", a, SafeTop + 0.01f, H, hw, hd, "Door");
            Door("safe_door", a, 0f, SafeTop - 0.01f, hw, hd, "Safe");

            // Операционная зона: дисплей сверху спереди
            var disp = Node("display", a, new Vector3(0, H + 0.04f, -hd + 0.08f), Vector3.zero);
            Box("Screen", disp.transform, Vector3.zero, new Vector3(0.18f, 0.12f, 0.015f), "Screen")
                .transform.localRotation = Quaternion.Euler(-25, 0, 0);

            // Сервисный блок
            var val = Node("validator", a, new Vector3(0, SafeTop + 0.16f, -0.02f), new Vector3(0, 0, -0.6f));
            Box("Housing", val.transform, Vector3.zero, new Vector3(0.22f, 0.16f, 0.3f), "Validator");

            var path = Node("transport_path", a, new Vector3(0, SafeTop + 0.035f, 0.02f), Vector3.zero);
            Box("Path", path.transform, Vector3.zero, new Vector3(0.26f, 0.03f, 0.4f), "Path");

            var ctrl = Node("controller", a, new Vector3(hw - 0.03f, SafeTop + 0.15f, 0.12f), Vector3.zero);
            Box("Board", ctrl.transform, Vector3.zero, new Vector3(0.01f, 0.16f, 0.2f), "Board");

            // Сейф
            var cas = Node("cassette", a, new Vector3(0, 0.17f, 0.0f), new Vector3(0, 0, -0.65f));
            Box("Cassette", cas.transform, Vector3.zero, new Vector3(0.26f, 0.26f, 0.38f), "Cassette");

            // Выключатель питания на задней стенке
            var sw = Node("power_switch", a, new Vector3(hw - 0.06f, 0.08f, hd + 0.01f), Vector3.zero);
            Box("Switch", sw.transform, Vector3.zero, new Vector3(0.04f, 0.03f, 0.02f), "Switch");

            return adm;
        }

        static void Door(string id, Transform parent, float y0, float y1, float hw, float hd, string mat)
        {
            float h = y1 - y0;
            var pivot = Node(id, parent, new Vector3(-hw, y0 + h / 2, -hd - 0.006f), Vector3.zero);
            var c = pivot.GetComponent<AdmComponent>();
            c.hingeAxis = Vector3.up;
            c.openAngle = 100f;
            Box("Panel", pivot.transform, new Vector3(hw, 0, 0), new Vector3(2 * hw, h, 0.012f), mat);
            Box("Handle", pivot.transform, new Vector3(2 * hw - 0.04f, 0, -0.015f), new Vector3(0.015f, 0.06f, 0.02f), "Board");
        }

        static GameObject Node(string id, Transform parent, Vector3 localPos, Vector3 removedOffset)
        {
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var c = go.AddComponent<AdmComponent>();
            c.definition = Defs[id];
            c.removedOffset = removedOffset;
            return go;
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
            var sel = camGo.AddComponent<Selector>();
            sel.cam = cam;

            var ui = new GameObject("HUD").AddComponent<DebugHud>();
            ui.machine = adm.GetComponent<AdmMachine>();
            ui.session = adm.GetComponent<TrainingSession>();
            ui.selector = sel;
            ui.orbit = orbit;
        }

        // ---------------- Утилиты ----------------

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, string mat, bool collider = true)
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

        static Material Mat(string key)
        {
            if (Mats.TryGetValue(key, out var m)) return m;
            var path = $"{MatDir}/M_{key}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(_shader);
                AssetDatabase.CreateAsset(m, path);
            }
            var color = key switch
            {
                "Floor" => new Color(0.35f, 0.35f, 0.37f),
                "Wall" => new Color(0.78f, 0.78f, 0.76f),
                "Body" => new Color(0.18f, 0.19f, 0.21f),
                "Door" => new Color(0.24f, 0.26f, 0.29f),
                "Safe" => new Color(0.30f, 0.31f, 0.33f),
                "Screen" => new Color(0.05f, 0.25f, 0.35f),
                "Validator" => new Color(0.55f, 0.58f, 0.62f),
                "Path" => new Color(0.75f, 0.55f, 0.20f),
                "Board" => new Color(0.10f, 0.45f, 0.20f),
                "Cassette" => new Color(0.65f, 0.15f, 0.15f),
                "Switch" => new Color(0.90f, 0.20f, 0.10f),
                _ => Color.gray
            };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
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

        static void AddSceneToBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
