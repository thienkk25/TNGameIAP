using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;

namespace TNGame.IAP.Editor
{
    /// <summary>
    /// Adds/removes the TNGAME_IAP_REVENUECAT scripting define depending on whether the RevenueCat SDK
    /// (assembly "revenuecat.purchases-unity") is in the project, so the adapter compiles automatically,
    /// whether RevenueCat was installed through UPM, OpenUPM or a .unitypackage.
    /// (Tự thêm/xoá define TNGAME_IAP_REVENUECAT tuỳ theo project có RevenueCat SDK hay không.)
    /// </summary>
    [InitializeOnLoad]
    internal static class RevenueCatDefineSync
    {
        public const string Define = "TNGAME_IAP_REVENUECAT";
        public const string RevenueCatAssembly = "revenuecat.purchases-unity";
        private const string AdapterAssembly = "TNGame.IAP.RevenueCat";

        private static readonly BuildTargetGroup[] Groups =
        {
            BuildTargetGroup.iOS,
            BuildTargetGroup.Android,
            BuildTargetGroup.Standalone
        };

        static RevenueCatDefineSync()
        {
            EditorApplication.delayCall += Sync;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
        }

        public static bool IsRevenueCatInstalled()
        {
            return CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                .Any(a => string.Equals(a.name, RevenueCatAssembly, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsDefineSet()
        {
            return GetDefines(EditorUserBuildSettings.selectedBuildTargetGroup).Contains(Define);
        }

        [MenuItem("Tools/TNGame IAP/Re-detect RevenueCat SDK", priority = 20)]
        public static void Sync()
        {
            SetDefine(IsRevenueCatInstalled());
        }

        private static void OnAssemblyCompiled(string assemblyPath, CompilerMessage[] messages)
        {
            // If RevenueCat was removed, the adapter fails to compile: drop the define so the project compiles again.
            // (Nếu gỡ RevenueCat, adapter sẽ lỗi biên dịch: tự gỡ define để project biên dịch lại được.)
            if (!assemblyPath.EndsWith(AdapterAssembly + ".dll", StringComparison.OrdinalIgnoreCase)) return;
            if (!messages.Any(m => m.type == CompilerMessageType.Error)) return;
            if (IsRevenueCatInstalled()) return;
            EditorApplication.delayCall += () => SetDefine(false);
        }

        private static void SetDefine(bool enabled)
        {
            var groups = new HashSet<BuildTargetGroup>(Groups) { EditorUserBuildSettings.selectedBuildTargetGroup };
            foreach (var group in groups)
            {
                if (group == BuildTargetGroup.Unknown) continue;
                var defines = GetDefines(group);
                var has = defines.Contains(Define);
                if (enabled == has) continue;

                if (enabled) defines.Add(Define);
                else defines.RemoveAll(d => d == Define);

                SetDefines(group, defines);
                UnityEngine.Debug.Log("[TNGame.IAP] " + (enabled ? "RevenueCat SDK detected, enabled " : "RevenueCat SDK not found, removed ") + Define +
                                      " for " + group + ".");
            }
        }

        private static List<string> GetDefines(BuildTargetGroup group)
        {
#if UNITY_2021_2_OR_NEWER
            var raw = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(group));
#else
            var raw = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
#endif
            return raw.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
        }

        private static void SetDefines(BuildTargetGroup group, List<string> defines)
        {
            var raw = string.Join(";", defines);
#if UNITY_2021_2_OR_NEWER
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(group), raw);
#else
            PlayerSettings.SetScriptingDefineSymbolsForGroup(group, raw);
#endif
        }
    }
}
