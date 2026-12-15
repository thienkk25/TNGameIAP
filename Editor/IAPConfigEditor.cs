using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TNGame.IAP.Editor
{
    /// <summary>Menu items: open/create the config. (Menu mở/tạo config.)</summary>
    internal static class IAPMenu
    {
        private const string ConfigFolder = "Assets/Resources";
        private const string ConfigPath = ConfigFolder + "/" + IAPConfig.ResourcesPath + ".asset";

        [MenuItem("Tools/TNGame IAP/Settings", priority = 0)]
        public static void OpenSettings()
        {
            var config = FindOrCreateConfig();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

        // ------------------------------------------------------------------ Store Mode switch (chuyển Store Mode)

        private const string StoreModeMenu = "Tools/TNGame IAP/Store Mode/";

        [MenuItem(StoreModeMenu + "Auto (Editor Mock, device RevenueCat)", priority = 10)]
        private static void UseAuto() => SetStoreMode(StoreMode.Auto);

        [MenuItem(StoreModeMenu + "Mock (fake purchases)", priority = 11)]
        private static void UseMock() => SetStoreMode(StoreMode.Mock);

        [MenuItem(StoreModeMenu + "RevenueCat (real purchases)", priority = 12)]
        private static void UseRevenueCat() => SetStoreMode(StoreMode.RevenueCat);

        [MenuItem(StoreModeMenu + "Auto (Editor Mock, device RevenueCat)", true)]
        private static bool UseAutoCheck() => CheckStoreMode(StoreModeMenu + "Auto (Editor Mock, device RevenueCat)", StoreMode.Auto);

        [MenuItem(StoreModeMenu + "Mock (fake purchases)", true)]
        private static bool UseMockCheck() => CheckStoreMode(StoreModeMenu + "Mock (fake purchases)", StoreMode.Mock);

        [MenuItem(StoreModeMenu + "RevenueCat (real purchases)", true)]
        private static bool UseRevenueCatCheck() => CheckStoreMode(StoreModeMenu + "RevenueCat (real purchases)", StoreMode.RevenueCat);

        private static bool CheckStoreMode(string path, StoreMode mode)
        {
            var config = Resources.Load<IAPConfig>(IAPConfig.ResourcesPath);
            Menu.SetChecked(path, config != null && config.storeMode == mode);
            return true;
        }

        private static void SetStoreMode(StoreMode mode)
        {
            SetStoreMode(FindOrCreateConfig(), mode);
        }

        /// <summary>Changes Store Mode with Undo support. (Đổi Store Mode, có Undo.)</summary>
        internal static void SetStoreMode(IAPConfig config, StoreMode mode)
        {
            if (config == null || config.storeMode == mode) return;
            Undo.RecordObject(config, "Store Mode " + mode);
            config.storeMode = mode;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            Debug.Log("[TNGame.IAP] Store Mode: " + mode + (Application.isPlaying ? " (applies from the next Play · áp dụng từ lần Play sau)" : "") + ".");
        }

        [MenuItem("Tools/TNGame IAP/Documentation", priority = 40)]
        public static void OpenDocs()
        {
            Application.OpenURL("https://github.com/thienkk25/TNGameIAP#readme");
        }

        [MenuItem("Tools/TNGame IAP/Clear Local IAP Data (Editor)", priority = 30)]
        public static void ClearLocalData()
        {
            if (!EditorUtility.DisplayDialog("TNGame IAP",
                    "Delete local inventory, transaction ledger, entitlement cache and Mock store purchases from PlayerPrefs?\n\n" +
                    "(Xoá kho đồ, sổ giao dịch, cache quyền lợi và giao dịch Mock trong PlayerPrefs?)", "Delete", "Cancel")) return;

            foreach (var key in new[] { "tngame.iap.inventory", "tngame.iap.ledger", "tngame.iap.entitlements", "tngame.iap.mock.state" })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            Debug.Log("[TNGame.IAP] Local IAP data cleared.");
        }

        internal static IAPConfig FindOrCreateConfig()
        {
            var config = Resources.Load<IAPConfig>(IAPConfig.ResourcesPath);
            if (config != null) return config;

            var guid = AssetDatabase.FindAssets("t:" + nameof(IAPConfig)).FirstOrDefault();
            if (guid != null)
            {
                var existing = AssetDatabase.LoadAssetAtPath<IAPConfig>(AssetDatabase.GUIDToAssetPath(guid));
                Debug.LogWarning("[TNGame.IAP] IAPConfig found at " + AssetDatabase.GetAssetPath(existing) + " but it must be at " + ConfigPath +
                                 " to be auto-loaded.");
                return existing;
            }

            if (!AssetDatabase.IsValidFolder(ConfigFolder)) AssetDatabase.CreateFolder("Assets", "Resources");
            config = ScriptableObject.CreateInstance<IAPConfig>();
            config.products.Add(new ProductDefinition("gems_100", ProductType.Consumable, null, new Reward("gem", 100)) { mockPrice = "$0.99" });
            config.products.Add(new ProductDefinition("remove_ads", ProductType.NonConsumable, "no_ads", new Reward("no_ads", 1)) { mockPrice = "$2.99" });
            config.products.Add(new ProductDefinition("vip_monthly", ProductType.Subscription) { isVip = true, mockPrice = "$4.99" });
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TNGame.IAP] Created " + ConfigPath + " with 3 example products. (Đã tạo config với 3 sản phẩm mẫu.)");
            return config;
        }
    }

    /// <summary>Inspector for IAPConfig with status and checks. (Inspector cho IAPConfig kèm trạng thái và kiểm tra.)</summary>
    [CustomEditor(typeof(IAPConfig))]
    internal sealed class IAPConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var config = (IAPConfig)target;

            EditorGUILayout.LabelField("TNGame IAP", EditorStyles.boldLabel);
            DrawStatus(config);
            EditorGUILayout.Space();

            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            var problems = config.Validate();
            if (problems.Count == 0)
            {
                EditorGUILayout.HelpBox("Configuration looks good. (Cấu hình hợp lệ.)", MessageType.Info);
            }
            else
            {
                foreach (var p in problems) EditorGUILayout.HelpBox(p, MessageType.Warning);
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate IAPIds.cs")) IAPIdsGenerator.Generate(config);
                if (GUILayout.Button("RevenueCat Dashboard")) Application.OpenURL("https://app.revenuecat.com");
            }
        }

        private static void DrawStatus(IAPConfig config)
        {
            var installed = RevenueCatDefineSync.IsRevenueCatInstalled();
            var defined = RevenueCatDefineSync.IsDefineSet();
            var path = AssetDatabase.GetAssetPath(config);

            if (!string.IsNullOrEmpty(path) && !path.EndsWith("Resources/" + IAPConfig.ResourcesPath + ".asset"))
                EditorGUILayout.HelpBox("Move this asset to Assets/Resources/" + IAPConfig.ResourcesPath + ".asset so it is auto-loaded.", MessageType.Error);

            if (!installed)
            {
                EditorGUILayout.HelpBox(
                    "RevenueCat Unity SDK not found. The Editor uses the Mock store; device builds need the SDK.\n" +
                    "Install: Package Manager > + > Add package from git URL > https://github.com/RevenueCat/purchases-unity.git?path=RevenueCat\n" +
                    "(Chưa có RevenueCat SDK. Editor dùng Mock store; build thật cần SDK.)",
                    MessageType.Warning);
            }
            else if (!defined)
            {
                EditorGUILayout.HelpBox("RevenueCat SDK found but " + RevenueCatDefineSync.Define + " is not set.", MessageType.Warning);
                if (GUILayout.Button("Enable RevenueCat adapter")) RevenueCatDefineSync.Sync();
            }
            else
            {
                EditorGUILayout.HelpBox("RevenueCat SDK detected - adapter enabled. (Đã nhận RevenueCat SDK.)", MessageType.None);
            }

            DrawStoreInUse(config, installed && defined);

            if (Application.isPlaying && GameIAP.Manager != null)
            {
                EditorGUILayout.HelpBox("Runtime: " + GameIAP.State + " | store " + GameIAP.Manager.Store.Name + 
                                        " | VIP " + GameIAP.IsVip +
                                        "\nUser: " + GameIAP.AppUserId +
                                        "\nActive entitlements: " + ActiveEntitlements(), MessageType.None);
            }
        }

        private static string ActiveEntitlements()
        {
            var active = GameIAP.Manager.Entitlements.Active;
            return active.Count == 0 ? "none" : string.Join(", ", active.Select(e => e.Id));
        }

        /// <summary>Which store the Editor and the next build use. (Store mà Editor và bản build kế tiếp sẽ dùng.)</summary>
        private static readonly StoreMode[] StoreModes = { StoreMode.Auto, StoreMode.Mock, StoreMode.RevenueCat };

        private static readonly GUIContent[] StoreModeLabels =
        {
            new GUIContent("Auto", "Editor uses Mock, device builds use RevenueCat. (Editor dùng Mock, bản build dùng RevenueCat.)"),
            new GUIContent("Mock", "Always the fake store, free purchases. Blocked in release builds. (Luôn dùng store giả, bị chặn ở bản release.)"),
            new GUIContent("RevenueCat", "Always RevenueCat, real purchases. (Luôn dùng RevenueCat, mua thật.)")
        };

        private static void DrawStoreInUse(IAPConfig config, bool revenueCatReady)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Store Mode", "Same as the Store Mode field below. (Giống ô Store Mode bên dưới.)"));
                var index = System.Array.IndexOf(StoreModes, config.storeMode);
                var next = GUILayout.Toolbar(index, StoreModeLabels);
                if (next != index && next >= 0) IAPMenu.SetStoreMode(config, StoreModes[next]);
            }

            if (Application.isPlaying)
                EditorGUILayout.HelpBox("Store Mode changes apply from the next Play. (Đổi Store Mode có hiệu lực từ lần Play sau.)", MessageType.None);

            var target = EditorUserBuildSettings.activeBuildTarget;
            string keyName;
            string key;
            switch (target)
            {
                case BuildTarget.iOS:
                case BuildTarget.tvOS:
                case BuildTarget.StandaloneOSX:
                    keyName = "Apple";
                    key = config.appleApiKey;
                    break;
                case BuildTarget.Android:
                    keyName = config.useAmazon ? "Amazon" : "Google";
                    key = config.useAmazon ? config.amazonApiKey : config.googleApiKey;
                    break;
                default:
                    keyName = null;
                    key = null;
                    break;
            }

            var editor = StoreModeStatus.ForEditor(config.storeMode, revenueCatReady);
            var build = StoreModeStatus.ForBuild(config.storeMode, revenueCatReady, target.ToString(), EditorUserBuildSettings.development, keyName,
                !string.IsNullOrWhiteSpace(key));

            var worst = editor.Level > build.Level ? editor.Level : build.Level;
            var type = worst == StoreStatusLevel.Error ? MessageType.Error : worst == StoreStatusLevel.Warning ? MessageType.Warning : MessageType.Info;
            EditorGUILayout.HelpBox("Store in use (Store đang dùng)\n• " + editor.Text + "\n• " + build.Text, type);
        }
    }

    /// <summary>
    /// Generates constants so typos in product/item/entitlement ids become compile errors.
    /// (Sinh hằng số để gõ sai id sẽ báo lỗi biên dịch.)
    /// </summary>
    internal static class IAPIdsGenerator
    {
        private const string OutputPath = "Assets/TNGameIAP/Generated/IAPIds.cs";

        public static void Generate(IAPConfig config)
        {
            var products = config.products.Where(p => p != null && !string.IsNullOrEmpty(p.id)).Select(p => p.id).Distinct().ToList();
            var items = config.products.Where(p => p?.rewards != null).SelectMany(p => p.rewards)
                .Where(r => r != null && !string.IsNullOrEmpty(r.itemId)).Select(r => r.itemId).Distinct().ToList();
            var entitlements = config.products.Where(p => p != null && p.HasEntitlement).Select(p => p.entitlementId).ToList();
            entitlements = entitlements.Distinct().ToList();

            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated> by TNGame IAP (Tools > TNGame IAP > Settings > Generate IAPIds.cs). Do not edit. </auto-generated>");
            sb.AppendLine("namespace TNGame.IAP.Generated");
            sb.AppendLine("{");
            AppendClass(sb, "IAPProducts", products);
            AppendClass(sb, "IAPItems", items);
            AppendClass(sb, "IAPEntitlements", entitlements);
            sb.AppendLine("}");

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllText(OutputPath, sb.ToString());
            AssetDatabase.ImportAsset(OutputPath);
            Debug.Log("[TNGame.IAP] Generated " + OutputPath);
        }

        private static void AppendClass(StringBuilder sb, string name, List<string> ids)
        {
            sb.AppendLine("    public static class " + name);
            sb.AppendLine("    {");
            var used = new HashSet<string>();
            foreach (var id in ids)
            {
                var ident = ToIdentifier(id);
                while (!used.Add(ident)) ident += "_";
                sb.AppendLine("        public const string " + ident + " = \"" + id.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\";");
            }

            sb.AppendLine("    }");
            sb.AppendLine();
        }

        private static string ToIdentifier(string id)
        {
            var sb = new StringBuilder();
            var upper = true;
            foreach (var c in id)
            {
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(upper ? char.ToUpperInvariant(c) : c);
                    upper = false;
                }
                else
                {
                    upper = true;
                }
            }

            if (sb.Length == 0 || char.IsDigit(sb[0])) sb.Insert(0, '_');
            return sb.ToString();
        }
    }
}
