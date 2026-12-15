# Changelog

All notable changes to this package are documented here. (Mọi thay đổi đáng chú ý của package được ghi tại đây.)

## [Unreleased]

### Added (Thêm mới)
- GitHub Actions: `ci.yml` (package checks, Unity Edit Mode tests on 2022.3 and 6000.0 with and without RevenueCat) and `release.yml` (GitHub Release from the `CHANGELOG` on tag push). (Workflow CI và phát hành.)
- Store Mode switch `Auto | Mock | RevenueCat` at the top of the config inspector and in `Tools > TNGame IAP > Store Mode`. (Nút chuyển Store Mode ở đầu inspector và trong menu Tools.)
- Config inspector shows which store the Editor and the next build will use, and warns when that build would fail (Mock in release, missing SDK, empty API key). (Inspector hiện store mà Editor và bản build sẽ dùng, cảnh báo khi build sẽ lỗi.)

### Deprecated (Không dùng nữa)
- `GameIAP.IsVip`, `EntitlementService.IsVip`, `IAPConfig.WithVipEntitlement` and the *Vip Entitlement Id* field (now hidden). Use `GameIAP.HasEntitlement("vip")` with your entitlement id. Existing code keeps working, with a compiler warning. (Bỏ `IsVip` và ô *Vip Entitlement Id*; dùng `GameIAP.HasEntitlement("vip")`. Code cũ vẫn chạy, chỉ có cảnh báo.)

### Changed (Thay đổi)
- `IAPEntitlementGate.entitlementId` defaults to `vip`; `IAPIds.cs` lists only entitlements used by products. (Mặc định `vip`; IAPIds chỉ liệt kê quyền lợi của các product.)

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
