# Changelog

All notable changes to this package are documented here. (Mọi thay đổi đáng chú ý của package được ghi tại đây.)

## [2.0.0] - 2026-12-15

### Added (Thêm mới)
- GitHub Actions: `ci.yml` (package checks, Unity Edit Mode tests on 2022.3 and 6000.0 with and without RevenueCat) and `release.yml` (GitHub Release from the `CHANGELOG` on tag push). (Workflow CI và phát hành.)
- Store Mode switch `Auto | Mock | RevenueCat` at the top of the config inspector and in `Tools > TNGame IAP > Store Mode`. (Nút chuyển Store Mode ở đầu inspector và trong menu Tools.)
- Config inspector shows which store the Editor and the next build will use, and warns when that build would fail (Mock in release, missing SDK, empty API key). (Inspector hiện store mà Editor và bản build sẽ dùng, cảnh báo khi build sẽ lỗi.)
- **Reward types**: each reward picks `Item` (stacks), `Unlock` (forever, no stacking), `Timed` (duration, buying again extends) or `Custom` (your code, with a Data text). Factories `Reward.Item / Unlock / Timed / Custom`. Old assets load as `Item`. (Loại phần thưởng: cộng dồn, mở khoá, có thời hạn, tuỳ chỉnh. Asset cũ tự thành Item.)
- `GameIAP.SetCustomRewardHandler`: Custom rewards are queued (persisted) until a handler is set, so none is lost. (Phần thưởng Custom được giữ lại tới khi có handler.)
- `GameIAP.HasTimed`, `GetTimeLeft`, `AddTime`; `RewardGrant.Type`, `Duration`, `Data`, `ProductId`. (API cho phần thưởng có thời hạn.)
- Rewards inspector shows only the fields of the chosen type, a duration editor (days / hours / minutes) and a hint on how to check it in code. (Inspector chỉ hiện ô cần thiết, kèm gợi ý code.)
- Sample `CustomRewardExample`. (Sample mới.)
- Product **Platforms** (`ProductDefinition.platforms`): `All`, `AppleOnly` or `GoogleOnly`. On the other platform the product is not loaded, `GameIAP.GetProduct` returns `null`, `Buy` fails with `ProductNotFound` and the Mock store hides it (in the Editor it follows the active build target). Builder `IAPConfig.SetPlatforms`. (Chọn nền tảng bán từng gói; ở nền tảng còn lại gói bị ẩn và không mua được.)

### Changed (Thay đổi)
- Product inspector hides **Is Vip** and **Entitlement Id** for Consumable products. If an old value is still set, the field stays visible with a warning and a **Clear** button. (Ẩn Is Vip và Entitlement Id với gói Consumable; còn giá trị cũ thì hiện kèm cảnh báo và nút Clear.)
- Product inspector hides **Google Product Id** for Apple Only products and **Apple Product Id** for Google Only products. (Ẩn ô mã store không dùng tới.)
- Product warnings are bilingual and say how to fix the problem, per product type. (Cảnh báo song ngữ, nói rõ cách sửa theo từng loại gói.)

### Changed, breaking (Thay đổi, không tương thích ngược)
- **VIP is set per product**: tick **Is Vip** (`ProductDefinition.isVip`) and buying that product makes `GameIAP.IsVip` true, forever for Non-Consumable and while active for Subscription. No RevenueCat entitlement needed. Builders `AddVipSubscription`, `AddVipLifetime`; event `GameIAP.VipChanged`; `GameIAP.VipEntitlementId` for server-granted VIP. (VIP đặt theo từng gói: tick Is Vip, mua là `IsVip` = true, không cần entitlement.)
- **Removed** `IAPConfig.vipEntitlementId` and `IAPConfig.WithVipEntitlement`: a RevenueCat entitlement named `vip` no longer turns `IsVip` on. Tick `Is Vip` on your VIP products, or keep checking `GameIAP.HasEntitlement("vip")`. (Bỏ `vipEntitlementId` và `WithVipEntitlement`.)
- `CustomerSnapshot.SubscriptionExpirations` (from RevenueCat `AllExpirationDates`). A subscription no longer needs an entitlement id when it is VIP. (Thêm ngày hết hạn từng gói đăng ký.)
- `IAPIds.cs` lists only entitlements used by products. (IAPIds chỉ liệt kê quyền lợi của các product.)

## [1.1.0] - 2026-12-04

### Added (Thêm mới)
- **Server-authoritative rewards**: `ValidationResult.GrantedOnServer(rewards, balances)`, `IAPConfig.serverAuthoritative`, `InventoryService.ApplyServerBalances`, `PurchaseResult.GrantedByServer`. (Server trao thưởng, client chỉ chép số dư.)
- **Richer `ValidationRequest`**: purchase date, price, currency, platform, store name, Google `OriginalJson` / `Signature`. (Thêm dữ liệu gửi cho server.)
- **Async / cloud storage**: `IAsyncIAPStorage`, `AsyncStorageAdapter` (offline cache, preload + merge, ledger union, push retry), `IPreloadableStorage`, `GameIAP.CustomStorage`. (Lưu trữ backend / cloud save bất đồng bộ.)
- **Server entitlements**: `IEntitlementProvider`, `GameIAP.AddEntitlementProvider`, `EntitlementService.SetExternal / ClearExternal / GetFromSource`, merged with RevenueCat and cached offline. (Quyền lợi do server cấp, gộp với RevenueCat.)
- **Pending deliveries**: `GameIAP.PendingDeliveries`, `GameIAP.RetryPendingDeliveries`, automatic retry on app resume (`IAPConfig.retryOnAppResume`). (Giao dịch chờ trao và thử lại.)
- `GameIAP.AddValidator`, `SetRewardHandler`, `AddEntitlementProvider` work **before** initialization, so purchases recovered at startup go through them. (Đăng ký được trước khi khởi tạo.)
- Samples: `ServerEntitlementProvider`, `CloudStorageExample`; `CustomServerValidator` now sends auth / idempotency headers and supports server grants. (Sample mới.)

### Changed (Thay đổi)
- `EconomyBridge` sample registers in `Awake` via `GameIAP.SetRewardHandler`. (Sample đăng ký trong Awake.)
- README section 12 rewritten as "Using your own server". (Viết lại mục 12 của README.)

## [1.0.0] - 2026-12-04

### Added (Thêm mới)
- `GameIAP` static facade: `Buy`, `BuyAsync`, `BuyPackage`, `Restore`, `IsVip`, `HasEntitlement`, `GetItem`, `TrySpendItem`, `GetPrice`, `LogIn`, `LogOut`. (Facade tĩnh GameIAP.)
- Four services: **Purchase**, **Validation**, **Inventory**, **Entitlements**. (Bốn dịch vụ: Thanh toán, Xác minh, Kho đồ, Quyền lợi.)
- `IAPConfig` ScriptableObject with fluent code builder and validation. (Asset cấu hình kèm builder bằng code.)
- RevenueCat adapter, compiled automatically when the RevenueCat Unity SDK is installed. (Adapter RevenueCat tự biên dịch khi có SDK.)
- Mock store for the Editor (success / cancel / fail / pending / network error, subscription expiry). (Store giả lập cho Editor.)
- Idempotent delivery ledger, recovery of paid-but-undelivered consumables, offline entitlement cache. (Sổ giao dịch chống trao trùng, trao lại giao dịch bị sót, cache quyền lợi offline.)
- Components: `IAPBuyButton`, `IAPRestoreButton`, `IAPEntitlementGate`. (Component kéo-thả.)
- Editor: `Tools > TNGame IAP` menu, config inspector, `IAPIds.cs` generator, automatic `TNGAME_IAP_REVENUECAT` define. (Công cụ Editor.)
- Quick Start sample and Edit Mode tests. (Sample và test.)
