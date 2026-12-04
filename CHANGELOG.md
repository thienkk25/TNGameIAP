# Changelog

All notable changes to this package are documented here. (Mọi thay đổi đáng chú ý của package được ghi tại đây.)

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
