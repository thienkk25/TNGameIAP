using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Registry of available store providers. The RevenueCat adapter registers itself automatically
    /// when the RevenueCat SDK is installed; you can register your own provider too.
    /// (Danh sách store provider. Adapter RevenueCat tự đăng ký khi có SDK; bạn có thể đăng ký provider riêng.)
    /// </summary>
    public static class StoreProviderRegistry
    {
        public const string RevenueCat = "RevenueCat";
        public const string Mock = "Mock";

        private static readonly Dictionary<string, Func<IStoreProvider>> s_factories = new Dictionary<string, Func<IStoreProvider>>
        {
            { Mock, () => new MockStoreProvider() }
        };

        public static void Register(string name, Func<IStoreProvider> factory)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Provider name is required.", nameof(name));
            s_factories[name] = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        public static bool IsRegistered(string name)
        {
            return name != null && s_factories.ContainsKey(name);
        }

        public static IStoreProvider Create(string name)
        {
            return s_factories.TryGetValue(name, out var f) ? f() : null;
        }

        /// <summary>True when the RevenueCat adapter is compiled in. (Đúng khi adapter RevenueCat đã được biên dịch.)</summary>
        public static bool HasRevenueCat => IsRegistered(RevenueCat);

        /// <summary>Picks the provider for a config. (Chọn provider theo config.)</summary>
        internal static IStoreProvider CreateFor(IAPConfig config, out IAPError error)
        {
            error = null;
            var releasePlayer = !Application.isEditor && !Debug.isDebugBuild;

            switch (config.storeMode)
            {
                case StoreMode.Mock:
                    if (releasePlayer)
                    {
                        error = new IAPError(IAPErrorCode.Configuration,
                            "Store Mode is Mock in a release build. Mock purchases are free, so they are blocked outside the Editor/development builds. Set Store Mode to Auto or RevenueCat.");
                        return null;
                    }

                    return Create(Mock);

                case StoreMode.RevenueCat:
                    if (!HasRevenueCat)
                    {
                        error = new IAPError(IAPErrorCode.Configuration, MissingRevenueCatMessage);
                        return null;
                    }

                    return Create(RevenueCat);

                default: // Auto
                    if (Application.isEditor) return Create(Mock);
                    if (HasRevenueCat) return Create(RevenueCat);
                    if (!releasePlayer)
                    {
                        IAPLog.Warning(MissingRevenueCatMessage + " Falling back to the Mock store because this is a development build.");
                        return Create(Mock);
                    }

                    error = new IAPError(IAPErrorCode.Configuration, MissingRevenueCatMessage);
                    return null;
            }
        }

        private const string MissingRevenueCatMessage =
            "RevenueCat adapter is not available. Install the RevenueCat Unity SDK (com.revenuecat.purchases-unity) " +
            "and make sure the scripting define TNGAME_IAP_REVENUECAT is set (Tools > TNGame IAP > Settings does it for you).";
    }
}
