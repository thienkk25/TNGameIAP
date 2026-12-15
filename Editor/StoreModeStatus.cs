namespace TNGame.IAP.Editor
{
    internal enum StoreStatusLevel
    {
        Ok = 0,
        Warning = 1,
        Error = 2
    }

    internal readonly struct StoreStatusLine
    {
        public readonly string Text;
        public readonly StoreStatusLevel Level;

        public StoreStatusLine(string text, StoreStatusLevel level)
        {
            Text = text;
            Level = level;
        }
    }

    /// <summary>
    /// Says which store the Editor and the next build will use, with the same rules as
    /// <see cref="StoreProviderRegistry"/>. Shown at the top of the IAPConfig inspector.
    /// (Cho biết Editor và bản build kế tiếp sẽ dùng store nào, theo đúng luật của StoreProviderRegistry.)
    /// </summary>
    internal static class StoreModeStatus
    {
        /// <param name="revenueCatReady">RevenueCat SDK installed and adapter enabled. (Đã có SDK và bật adapter.)</param>
        public static StoreStatusLine ForEditor(StoreMode mode, bool revenueCatReady)
        {
            if (mode != StoreMode.RevenueCat)
                return new StoreStatusLine("Editor: Mock store, fake and free purchases. (Editor: store giả lập, mua miễn phí.)", StoreStatusLevel.Ok);

            if (!revenueCatReady)
                return new StoreStatusLine(
                    "Editor: RevenueCat, but the SDK is not installed, so initialization fails. Use Auto to test with Mock. " +
                    "(Editor: chưa có RevenueCat SDK nên khởi tạo sẽ lỗi. Chọn Auto để test bằng Mock.)", StoreStatusLevel.Error);

            return new StoreStatusLine(
                "Editor: RevenueCat. The SDK only buys on iOS / Android devices, so purchases do not work here. Use Auto to test with Mock. " +
                "(Editor: RevenueCat chỉ mua được trên thiết bị, trong Editor sẽ không mua được. Chọn Auto để test bằng Mock.)",
                StoreStatusLevel.Warning);
        }

        /// <param name="target">Build target name, e.g. "Android". (Tên nền tảng build.)</param>
        /// <param name="developmentBuild">"Development Build" is ticked in Build Settings. (Đã tick Development Build.)</param>
        /// <param name="apiKeyName">Key the target needs ("Apple", "Google", "Amazon"), or null to skip the check. (Khoá cần cho nền tảng, null để bỏ qua.)</param>
        /// <param name="hasApiKey">That key is filled in. (Khoá đó đã được nhập.)</param>
        public static StoreStatusLine ForBuild(StoreMode mode, bool revenueCatReady, string target, bool developmentBuild, string apiKeyName,
            bool hasApiKey)
        {
            var build = target + (developmentBuild ? " development build" : " release build");

            if (mode == StoreMode.Mock)
            {
                if (developmentBuild)
                    return new StoreStatusLine(
                        build + ": Mock store, free purchases. Switch to Auto before release. " +
                        "(Bản build dùng Mock, mua miễn phí. Đổi về Auto trước khi phát hành.)", StoreStatusLevel.Warning);

                return new StoreStatusLine(
                    build + ": Mock is blocked in release builds, so initialization fails. Use Auto or RevenueCat. " +
                    "(Bản release chặn Mock nên khởi tạo sẽ lỗi. Chọn Auto hoặc RevenueCat.)", StoreStatusLevel.Error);
            }

            if (revenueCatReady)
            {
                if (apiKeyName != null && !hasApiKey)
                    return new StoreStatusLine(
                        build + ": RevenueCat, but the " + apiKeyName + " API key is empty, so initialization fails. " +
                        "(Bản build dùng RevenueCat nhưng chưa nhập khoá API " + apiKeyName + ".)", StoreStatusLevel.Error);

                return new StoreStatusLine(build + ": RevenueCat, real purchases. (Bản build dùng RevenueCat, mua thật.)", StoreStatusLevel.Ok);
            }

            if (mode == StoreMode.Auto && developmentBuild)
                return new StoreStatusLine(
                    build + ": Mock, because the RevenueCat SDK is not installed (fallback for development builds only). " +
                    "(Chưa có RevenueCat SDK nên bản development tạm dùng Mock.)", StoreStatusLevel.Warning);

            return new StoreStatusLine(
                build + ": no store, the RevenueCat SDK is not installed, so initialization fails. " +
                "(Chưa có RevenueCat SDK nên khởi tạo sẽ lỗi.)", StoreStatusLevel.Error);
        }
    }
}
