#if UNITY_EDITOR
using System.Collections.Generic;
using Beshbarmak.Cooking;
using Beshbarmak.Interaction;
using Beshbarmak.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beshbarmak.EditorTools
{
    /// Меню Beshbarmak → Build Cooking Setup: расставляет в сцене Kitchen раковину, кладовую, продукты, утварь,
    /// превращает плиту/столы/кастрюли в рабочие поверхности и добавляет GameDirector + HUD. Можно запускать повторно.
    public static class CookingSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Kitchen.unity";
        const float Raise = 0.2f;                 // насколько подняты столы/плита/столешница
        const float TableTop = 0.77f + Raise;
        const float CounterTop = 0.90f + Raise;

        static Transform Deep(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.name == name) return t;
            return null;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        [MenuItem("Beshbarmak/Build Cooking Setup")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            var kitchen = Deep("Kitchen");
            var table = Deep("Table");
            var counter = Deep("Counter");
            var stove = Deep("Stove");
            var potBig = Deep("Pot_Meat");
            var potSmall = Deep("Pot_Small_1");
            if (kitchen == null || table == null || counter == null || stove == null || potBig == null || potSmall == null)
            {
                Debug.LogError("CookingSceneBuilder: в сцене Kitchen не найдены Kitchen/Table/Counter/Stove/Pot_Meat/Pot_Small_1.");
                return;
            }

            var old = Deep("Cooking");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var oldSnaps = stove.Find("CookingSnaps");
            if (oldSnaps != null) Object.DestroyImmediate(oldSnaps.gameObject);

            RaiseFurniture(table, counter, stove, potBig, potSmall);

            var cooking = new GameObject("Cooking").transform;
            var items = new GameObject("Items").transform;
            items.SetParent(cooking, false);

            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Kitchen/Furniture_Wood.mat");

            // ---------- поверхности ----------
            var sTable = GetOrAdd<PlacementSurface>(table.gameObject);
            sTable.snaps.Clear(); sTable.snapOnly = false; sTable.accepts = new ItemKind[0];

            var sCounter = GetOrAdd<PlacementSurface>(counter.gameObject);
            sCounter.parentOverride = kitchen;
            sCounter.snaps.Clear(); sCounter.snapOnly = false; sCounter.accepts = new ItemKind[0];

            BuildStove(stove);
            var sink = BuildSink(cooking, wood);
            BuildPantry(cooking, wood, items);

            // ---------- кастрюли ----------
            SetupPot(potBig, ItemKind.Pot, "Большая кастрюля", CookingRules.BigPotCapacity, 0.32f, 0.17f, 4);
            SetupPot(potSmall, ItemKind.SmallPot, "Маленькая кастрюля", CookingRules.SmallPotCapacity, 0.2f, 0.10f, 2);

            // ---------- стол: утварь ----------
            var board = Make<Item>(items, "CuttingBoard", ItemKind.Board, "Разделочная доска", new Vector3(-1.55f, TableTop, -1.52f));
            var bs = board.gameObject.AddComponent<PlacementSurface>();
            bs.isBoard = true; bs.snapOnly = true; bs.snapRadius = 0.3f;
            bs.accepts = new[] { ItemKind.Meat, ItemKind.Potato, ItemKind.Onion };
            for (int i = 0; i < 2; i++)
            {
                var sn = new GameObject(i == 0 ? "SnapL" : "SnapR").transform;
                sn.SetParent(board.transform, false);
                sn.localPosition = new Vector3(i == 0 ? -0.13f : 0.13f, 0.03f, 0f);
                bs.snaps.Add(sn);
            }

            var bowl = Make<Bowl>(items, "DoughBowl", ItemKind.Bowl, "Миска для теста", new Vector3(-2.02f, TableTop, -1.42f));
            var lidSnap = new GameObject("LidSnap").transform;
            lidSnap.SetParent(bowl.transform, false);
            lidSnap.localPosition = new Vector3(0f, 0.12f, 0f);
            bowl.lidSnap = lidSnap;
            var lid = Make<Item>(items, "BowlLid", ItemKind.Lid, "Крышка для миски", new Vector3(-1.98f, TableTop, -1.82f));
            bowl.lid = lid;
            var dough = Make<Dough>(bowl.transform, "Dough", ItemKind.Dough, "Тесто", bowl.transform.position + new Vector3(0, 0.1f, 0));
            dough.gameObject.SetActive(false);
            bowl.dough = dough;

            Make<Item>(items, "Knife_Veg", ItemKind.KnifeVeg, "Нож для лука и картофеля", new Vector3(-1.15f, TableTop, -1.45f));
            Make<Item>(items, "Knife_Meat", ItemKind.KnifeMeat, "Нож для мяса", new Vector3(-1.0f, TableTop, -1.45f));
            Make<Item>(items, "Knife_Dough", ItemKind.KnifeDough, "Нож для теста", new Vector3(-0.85f, TableTop, -1.45f));
            Make<Item>(items, "Peeler", ItemKind.Peeler, "Чистилка для картофеля", new Vector3(-0.65f, TableTop, -1.45f));
            Make<Item>(items, "RollingPin", ItemKind.RollingPin, "Скалка", new Vector3(-0.4f, TableTop, -1.75f));
            Make<Ladle>(items, "Ladle", ItemKind.Ladle, "Половник", new Vector3(-0.3f, TableTop, -1.35f));
            Make<Plate>(items, "BigPlate", ItemKind.Plate, "Большая тарелка", new Vector3(0.49f, CounterTop, 1.91f));

            // ---------- директор + HUD ----------
            var dir = new GameObject("GameDirector");
            dir.transform.SetParent(cooking, false);
            dir.AddComponent<GameDirector>();
            dir.AddComponent<CookingHUD>();
            dir.AddComponent<DayNightCycle>();
            BuildClock(cooking);

            // Игрок: PlayerInteractor уже должен быть на Player
            var player = Deep("Player");
            if (player != null && player.GetComponent<PlayerInteractor>() == null)
                Debug.LogWarning("На объекте Player нет PlayerInteractor — добавь его.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Cooking setup построен и сцена Kitchen сохранена.");
        }

        public static void BuildBatch() => Build();

        // ------------------------------------------------------------------ фабрика предметов

        static T Make<T>(Transform parent, string name, ItemKind kind, string display, Vector3 pos, float yaw = 0f) where T : Item
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            ModelFactory.Build(kind, go);
            var it = go.AddComponent<T>();
            it.kind = kind;
            it.displayName = display;
            it.restLift = ModelFactory.RestLift(kind);
            ModelFactory.HoldPose(kind, out var hp, out var he);
            it.holdPos = hp;
            it.holdEuler = he;
            return it;
        }

        static Ingredient MakeIngredient(Transform parent, string name, IngredientType type, string display, Vector3 pos)
        {
            ItemKind k = type == IngredientType.Meat ? ItemKind.Meat : type == IngredientType.Potato ? ItemKind.Potato : ItemKind.Onion;
            var ing = Make<Ingredient>(parent, name, k, display, pos);
            ing.type = type;
            switch (type)
            {
                case IngredientType.Meat:
                    ing.size = new Vector3(0.26f, 0.08f, 0.14f);
                    ing.rawColor = new Color(0.72f, 0.2f, 0.2f);
                    ing.cookedColor = new Color(0.58f, 0.4f, 0.3f);
                    ing.holdPos = new Vector3(0.2f, -0.22f, 0.5f);
                    break;
                case IngredientType.Potato:
                    ing.size = new Vector3(0.13f, 0.10f, 0.10f);
                    ing.rawColor = new Color(0.9f, 0.82f, 0.5f);
                    ing.cookedColor = new Color(0.97f, 0.9f, 0.58f);
                    ing.skinColor = new Color(0.5f, 0.35f, 0.2f);
                    ing.peelTime = 0.7f;
                    break;
                case IngredientType.Onion:
                    ing.size = new Vector3(0.105f, 0.10f, 0.10f);
                    ing.rawColor = new Color(0.95f, 0.93f, 0.85f);
                    ing.cookedColor = new Color(0.88f, 0.8f, 0.55f);
                    ing.skinColor = new Color(0.78f, 0.55f, 0.25f);
                    ing.peelTime = 0.9f;
                    break;
            }
            return ing;
        }

        static void SetupPot(Transform t, ItemKind kind, string display, float cap, float rim, float radius, int max)
        {
            var old = t.GetComponent<PotInteractable>();
            if (old != null) Object.DestroyImmediate(old);
            if (t.GetComponentInChildren<Collider>(true) == null)
            {
                var b = t.Find("Body");
                var bc = t.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, rim * 0.5f, 0f);
                bc.size = new Vector3(b != null ? b.localScale.x + 0.14f : 0.5f, rim, b != null ? b.localScale.z + 0.02f : 0.4f);
            }
            var pot = GetOrAdd<Pot>(t.gameObject);
            pot.kind = kind;
            pot.displayName = display;
            pot.capacity = cap;
            pot.rimHeight = rim;
            pot.innerRadius = radius;
            pot.maxContents = max;
            ModelFactory.HoldPose(kind, out var hp, out var he);
            pot.holdPos = hp;
            pot.holdEuler = he;
            EditorUtility.SetDirty(pot);
        }

        // ------------------------------------------------------------------ часы на стене

        static void BuildClock(Transform parent)
        {
            // на передней стене (над рабочим столом), лицом в комнату; локальная +Z смотрит в стену
            var root = new GameObject("WallClock");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-1.2f, 2.0f, -2.285f);
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var clock = root.AddComponent<WallClock>();

            var face = Mats.Get("ClockFace", new Color(0.96f, 0.95f, 0.9f));
            var rim = Mats.Get("ClockRim", new Color(0.2f, 0.12f, 0.08f));
            var dark = Mats.Get("ClockDark", new Color(0.08f, 0.08f, 0.1f));
            var red = Mats.Get("ClockRed", new Color(0.9f, 0.1f, 0.1f));

            Disc(root.transform, "Rim", new Vector3(0, 0, 0.012f), 0.58f, rim);
            Disc(root.transform, "Face", new Vector3(0, 0, 0.0f), 0.5f, face);

            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                var t = Block(root.transform, "Tick" + i, new Vector3(Mathf.Sin(a) * 0.21f, Mathf.Cos(a) * 0.21f, -0.012f),
                    new Vector3(0.012f, i % 3 == 0 ? 0.05f : 0.03f, 0.006f), dark);
                t.transform.localRotation = Quaternion.Euler(0, 0, -i * 30f);
            }

            clock.hourPivot = Hand(root.transform, "HourPivot", 0.11f, 0.018f, dark);
            clock.minutePivot = Hand(root.transform, "MinutePivot", 0.18f, 0.011f, dark);
            var m = Block(root.transform, "SunsetMarker", new Vector3(0, 0.215f, -0.016f), new Vector3(0.03f, 0.05f, 0.008f), red);
            clock.sunsetMarker = m.transform;
        }

        static void Disc(Transform parent, string name, Vector3 pos, float diameter, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.transform.localScale = new Vector3(diameter, 0.01f, diameter);
            g.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(g.GetComponent<Collider>());
        }

        static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static Transform Hand(Transform parent, string name, float length, float width, Material m)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(0, 0, -0.018f);
            Block(pivot, "Arm", new Vector3(0, length * 0.5f, 0), new Vector3(width, length, 0.006f), m);
            return pivot;
        }

        // ------------------------------------------------------------------ подъём мебели

        static void RaiseFurniture(Transform table, Transform counter, Transform stove, Transform potBig, Transform potSmall)
        {
            var up = Vector3.up;
            var top = table.Find("Top");
            if (top != null && top.localPosition.y < 0.8f)          // защита от повторного подъёма
            {
                top.localPosition += up * Raise;
                foreach (Transform c in table)
                    if (c.name == "Leg")
                    {
                        var sc = c.localScale; sc.y += Raise; c.localScale = sc;
                        c.localPosition += up * (Raise * 0.5f);
                    }
            }
            if (counter.localScale.y < 1.0f)
            {
                var sc = counter.localScale; sc.y += Raise; counter.localScale = sc;
                counter.localPosition += up * (Raise * 0.5f);
            }
            var body = stove.Find("Body");
            if (body != null && body.localScale.y < 0.95f)
            {
                foreach (Transform c in stove)
                {
                    if (c.name == "Body")
                    {
                        var sc = c.localScale; sc.y += Raise; c.localScale = sc;
                        c.localPosition += up * (Raise * 0.5f);
                    }
                    else c.localPosition += up * Raise;
                }
            }
            potBig.position = new Vector3(potBig.position.x, 0.86f + Raise, potBig.position.z);
            potSmall.position = new Vector3(potSmall.position.x, 0.86f + Raise, potSmall.position.z);
        }

        // ------------------------------------------------------------------ плита

        static void BuildStove(Transform stove)
        {
            var surf = GetOrAdd<PlacementSurface>(stove.gameObject);
            surf.snaps.Clear();
            surf.snapOnly = true;
            surf.snapRadius = 0.35f;
            surf.accepts = new[] { ItemKind.Pot, ItemKind.SmallPot };

            var root = new GameObject("CookingSnaps").transform;
            root.SetParent(stove, false);

            float[] xs = { -0.5f, 0.1f, 0.55f };
            var low = Mats.Get("FlameLow", new Color(1f, 0.55f, 0.1f));
            var high = Mats.Get("FlameHigh", new Color(1f, 0.25f, 0.05f));

            for (int i = 0; i < 3; i++)
            {
                var snap = new GameObject("Burner" + i).transform;
                snap.SetParent(root, false);
                snap.localPosition = new Vector3(xs[i], 0.86f + Raise, 0f);
                var slot = snap.gameObject.AddComponent<BurnerSlot>();
                surf.snaps.Add(snap);

                slot.flameLow = Flame(snap, "FlameLow", 0.16f, 0.012f, low);
                slot.flameHigh = Flame(snap, "FlameHigh", i == 0 ? 0.34f : 0.2f, 0.03f, high);
                slot.flameLow.SetActive(false);
                slot.flameHigh.SetActive(false);

                // ручка: крупный невидимый коллайдер перед плитой
                var knob = new GameObject("KnobHit" + i);
                knob.transform.SetParent(root, false);
                knob.transform.localPosition = new Vector3(xs[i], 0.72f + Raise, -0.40f);
                var bc = knob.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.1f, 0.1f, 0.08f);
                var bk = knob.AddComponent<BurnerKnob>();
                bk.slot = slot;

                foreach (Transform c in stove)
                {
                    if (c.name == "Knob" && Mathf.Abs(c.localPosition.x - xs[i]) < 0.05f)
                    {
                        slot.knobRenderer = c.GetComponent<Renderer>();
                        break;
                    }
                }
            }
            EditorUtility.SetDirty(surf);
        }

        static GameObject Flame(Transform parent, string name, float diameter, float height, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0f, 0.01f + height * 0.5f, 0f);
            g.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            g.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        // ------------------------------------------------------------------ раковина

        static Sink BuildSink(Transform parent, Material wood)
        {
            var root = new GameObject("Sink");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(0f, 0f, 1.95f);
            var sink = root.AddComponent<Sink>();
            var steel = Mats.Get("SinkSteel", new Color(0.75f, 0.78f, 0.82f), 0.6f);

            Prim(root.transform, "Floor", new Vector3(0f, 0.91f + Raise, 0f), new Vector3(0.62f, 0.02f, 0.5f), steel);
            Prim(root.transform, "WallFront", new Vector3(0f, 0.95f + Raise, -0.235f), new Vector3(0.62f, 0.1f, 0.03f), steel);
            Prim(root.transform, "WallBack", new Vector3(0f, 0.95f + Raise, 0.235f), new Vector3(0.62f, 0.1f, 0.03f), steel);
            Prim(root.transform, "WallL", new Vector3(-0.295f, 0.95f + Raise, 0f), new Vector3(0.03f, 0.1f, 0.44f), steel);
            Prim(root.transform, "WallR", new Vector3(0.295f, 0.95f + Raise, 0f), new Vector3(0.03f, 0.1f, 0.44f), steel);

            var snap = new GameObject("SinkSnap").transform;
            snap.SetParent(root.transform, false);
            snap.localPosition = new Vector3(0f, 0.92f + Raise, 0f);
            snap.gameObject.AddComponent<SinkSlot>().sink = sink;

            var surf = root.AddComponent<PlacementSurface>();
            surf.snaps.Add(snap);
            surf.snapOnly = true;
            surf.snapRadius = 0.5f;
            surf.accepts = new[] { ItemKind.Pot, ItemKind.SmallPot, ItemKind.Bowl };

            // кран
            var tapRoot = new GameObject("Tap").transform;
            tapRoot.SetParent(root.transform, false);
            var tap = tapRoot.gameObject.AddComponent<Tap>();
            tap.sink = sink;
            Prim(tapRoot, "Column", new Vector3(0f, 1.15f + Raise, 0.3f), new Vector3(0.06f, 0.5f, 0.06f), steel);
            Prim(tapRoot, "Spout", new Vector3(0f, 1.38f + Raise, 0.15f), new Vector3(0.04f, 0.04f, 0.3f), steel);
            Prim(tapRoot, "Handle", new Vector3(0f, 1.3f + Raise, 0.26f), new Vector3(0.12f, 0.03f, 0.03f),
                Mats.Get("TapHandle", new Color(0.2f, 0.4f, 0.8f)));

            var stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stream.name = "Stream";
            stream.transform.SetParent(root.transform, false);
            stream.transform.localPosition = new Vector3(0f, 1.15f + Raise, 0f);
            stream.transform.localScale = new Vector3(0.025f, 0.23f, 0.025f);
            stream.GetComponent<Renderer>().sharedMaterial = Mats.Get("Water", new Color(0.45f, 0.7f, 0.95f));
            Object.DestroyImmediate(stream.GetComponent<Collider>());
            stream.SetActive(false);
            sink.stream = stream;
            return sink;
        }

        static GameObject Prim(Transform parent, string name, Vector3 localPos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        // ------------------------------------------------------------------ кладовая со столом и продуктами

        static void BuildPantry(Transform cooking, Material wood, Transform items)
        {
            var root = new GameObject("PantryTable");
            root.transform.SetParent(cooking, false);
            root.transform.position = new Vector3(1.95f, 0f, -1.3f);

            var top = Prim(root.transform, "Top", new Vector3(0f, 0.745f + Raise, 0f), new Vector3(0.7f, 0.05f, 1.9f), wood);
            foreach (var sx in new[] { -0.3f, 0.3f })
                foreach (var sz in new[] { -0.9f, 0.9f })
                    Prim(root.transform, "Leg", new Vector3(sx, 0.36f + Raise * 0.5f, sz), new Vector3(0.05f, 0.72f + Raise, 0.05f), wood);

            var surf = root.AddComponent<PlacementSurface>();
            surf.accepts = new ItemKind[0];

            float y = TableTop;
            MakeIngredient(items, "Meat_Raw", IngredientType.Meat, "Сырое мясо", new Vector3(1.95f, y + 0.04f, -2.0f));
            MakeIngredient(items, "Potato_1", IngredientType.Potato, "Картофель", new Vector3(1.80f, y + 0.05f, -1.7f));
            MakeIngredient(items, "Potato_2", IngredientType.Potato, "Картофель", new Vector3(2.05f, y + 0.05f, -1.7f));
            MakeIngredient(items, "Onion_1", IngredientType.Onion, "Лук", new Vector3(1.9f, y + 0.05f, -1.45f));

            var flour = Make<Item>(items, "Flour", ItemKind.Flour, "Мука", new Vector3(1.95f, y, -1.15f));
            flour.pourRate = 0.35f;
            var eggs = Make<Item>(items, "Eggs", ItemKind.Eggs, "Яйца", new Vector3(1.8f, y, -0.9f));
            eggs.charges = 6;
            Make<Item>(items, "Oil", ItemKind.Oil, "Растительное масло", new Vector3(2.1f, y, -0.9f));
            var salt = Make<Item>(items, "Salt", ItemKind.Salt, "Соль", new Vector3(1.8f, y, -0.65f));
            salt.pourRate = 1.2f;
            var pepper = Make<Item>(items, "Pepper", ItemKind.Pepper, "Перец", new Vector3(2.05f, y, -0.65f));
            pepper.pourRate = 0.35f;
        }
    }
}
#endif
