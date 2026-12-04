# TNGame IAP

**Drop-in In-App Purchases for any Unity game, powered by RevenueCat.**
*(Gói In-App Purchase gắn vào là chạy cho mọi game Unity, chạy trên nền RevenueCat.)*

One config asset, one static API. You get Purchase, Validation, Inventory and Entitlements (VIP) on the App Store and Google Play without writing separate payment code for iOS and Android.
*(Một asset cấu hình, một API tĩnh. Bạn có sẵn Thanh toán, Xác minh, Kho đồ và Quyền lợi (VIP) cho App Store và Google Play, không phải viết code thanh toán riêng cho iOS và Android.)*

```csharp
GameIAP.Buy("gems_100", result =>
{
    if (result.IsSuccess) ShowToast("+100 gems!");   // rewards are already in the inventory (thưởng đã vào kho)
});

if (GameIAP.IsVip) EnableVipPerks();                  // entitlement "vip" (quyền lợi "vip")
long gems = GameIAP.GetItem("gem");
```

---

## Table of contents (Mục lục)

1. [Architecture (Kiến trúc)](#1-architecture-kiến-trúc)
2. [Features (Tính năng)](#2-features-tính-năng)
3. [Requirements (Yêu cầu)](#3-requirements-yêu-cầu)
4. [Installation (Cài đặt)](#4-installation-cài-đặt)
5. [Quick start in 5 minutes (Bắt đầu nhanh trong 5 phút)](#5-quick-start-in-5-minutes-bắt-đầu-nhanh-trong-5-phút)
6. [Store and RevenueCat setup (Cấu hình Store và RevenueCat)](#6-store-and-revenuecat-setup-cấu-hình-store-và-revenuecat) — incl. [API keys (Khoá API)](#61-api-keys-setup-cấu-hình-khoá-api)
7. [Configuration reference (Tham chiếu cấu hình)](#7-configuration-reference-tham-chiếu-cấu-hình)
8. [Usage examples (Ví dụ sử dụng)](#8-usage-examples-ví-dụ-sử-dụng)
9. [How a purchase flows (Luồng xử lý một giao dịch)](#9-how-a-purchase-flows-luồng-xử-lý-một-giao-dịch)
10. [Testing (Kiểm thử)](#10-testing-kiểm-thử)
11. [API reference (Tham chiếu API)](#11-api-reference-tham-chiếu-api)
12. [Advanced (Nâng cao)](#12-advanced-nâng-cao)
13. [Troubleshooting / FAQ (Xử lý sự cố / Hỏi đáp)](#13-troubleshooting--faq-xử-lý-sự-cố--hỏi-đáp)
14. [Package layout (Cấu trúc package)](#14-package-layout-cấu-trúc-package)
15. [License (Giấy phép)](#15-license-giấy-phép)

---

## 1. Architecture (Kiến trúc)

The system has four layers. Your game only talks to `GameIAP`. *(Hệ thống có 4 lớp. Game của bạn chỉ làm việc với `GameIAP`.)*

```
┌──────────────────────────────────────────────────────────────────────┐
│ Unity Game                                                           │
│ Shop UI · Player Inventory · Game Economy                            │
└───────────────────────────────┬──────────────────────────────────────┘
                                │  GameIAP.Buy / IsVip / GetItem ...
                                │  (internal API · API nội bộ)
┌───────────────────────────────▼──────────────────────────────────────┐
│ Game IAP Manager  (TNGame.IAP)                                       │
│ ┌────────────┐ ┌────────────┐ ┌────────────┐ ┌──────────────────────┐ │
│ │ Purchase   │ │ Validation │ │ Inventory  │ │ Entitlements         │ │
│ │ Thanh toán │ │ Xác minh   │ │ Vật phẩm   │ │ VIP, quyền lợi       │ │
│ └────────────┘ └────────────┘ └────────────┘ └──────────────────────┘ │
│                IStoreProvider  (RevenueCat | Mock | custom)          │
└───────────────────────────────┬──────────────────────────────────────┘
┌───────────────────────────────▼──────────────────────────────────────┐
│ RevenueCat SDK                                                       │
│ Purchase · CustomerInfo · Offerings · Restore                        │
└───────────────┬──────────────────────────────────────┬───────────────┘
┌───────────────▼───────────────┐      ┌───────────────▼───────────────┐
│ App Store (StoreKit)          │      │ Google Play (Billing)         │
└───────────────────────────────┘      └───────────────────────────────┘
```

| Layer (Lớp) | Responsibility (Trách nhiệm) |
|---|---|
| **Purchase** *(Thanh toán)* | Opens the store payment sheet, handles cancel / pending / errors, Restore, and recovers paid-but-undelivered purchases. *(Mở màn hình thanh toán, xử lý huỷ / chờ / lỗi, Khôi phục, và trao lại giao dịch đã trả tiền nhưng chưa trao.)* |
| **Validation** *(Xác minh)* | Built-in check of the CustomerInfo returned by RevenueCat, plus your own validators (e.g. your backend). Nothing is granted if a validator rejects. *(Kiểm tra CustomerInfo từ RevenueCat, cộng thêm validator của bạn. Validator từ chối thì không trao gì.)* |
| **Inventory** *(Vật phẩm)* | Item balances (gems, coins…), owned non-consumables, exactly-once delivery ledger. Can forward rewards to your own economy. *(Số dư vật phẩm, sản phẩm vĩnh viễn đã sở hữu, sổ trao đúng một lần. Có thể chuyển thưởng sang hệ thống kinh tế riêng.)* |
| **Entitlements** *(Quyền lợi)* | VIP, no-ads, premium pass… from RevenueCat, cached for offline play, with expiry checks. *(VIP, gỡ quảng cáo, premium… từ RevenueCat, cache để chơi offline, có kiểm tra hết hạn.)* |

RevenueCat handles store communication, receipt validation and entitlement state. You do not write one payment stack for iOS and another for Android.
*(RevenueCat lo giao tiếp với Store, xác minh giao dịch và cung cấp trạng thái quyền lợi. Bạn không cần viết riêng một bộ thanh toán cho iOS và một bộ cho Android.)*

---

## 2. Features (Tính năng)

- **One-line API**: `GameIAP.Buy("id")`, with callbacks, `async/await` or global events. *(API một dòng: callback, async/await hoặc sự kiện toàn cục.)*
- **Zero-code setup**: `Tools ▸ TNGame IAP ▸ Settings` creates the config with sample products, and it auto-initializes on start. *(Cấu hình không cần code, tự khởi tạo khi chạy.)*
- **Three product types**: Consumable, Non-Consumable, Subscription. Rewards and entitlements are configured per product. *(Ba loại sản phẩm, cấu hình thưởng và quyền lợi theo từng sản phẩm.)*
- **Exactly-once delivery**: a transaction ledger means a purchase is never granted twice, even after a crash. *(Trao đúng một lần: không bao giờ trao trùng, kể cả khi crash.)*
- **Recovery**: consumables that were paid but not delivered (crash, approved pending payment) are granted on the next sync. *(Trao lại giao dịch bị sót.)*
- **Offline VIP**: the last entitlement state is cached and expiry is checked locally. *(VIP offline: cache trạng thái và kiểm tra hết hạn tại máy.)*
- **Mock store in the Editor**: test success, cancel, failure, pending, network error and subscription expiry without a device. *(Store giả lập trong Editor để test mọi tình huống mà không cần thiết bị.)*
- **Pluggable**: custom validators, custom reward handler (your own wallet), custom storage (cloud save), custom store provider. *(Mở rộng được: validator, handler thưởng, lưu trữ, store provider tuỳ chỉnh.)*
- **No-code components**: `IAPBuyButton`, `IAPRestoreButton`, `IAPEntitlementGate`. *(Component kéo-thả không cần code.)*
- **Typo-safe ids**: generate `IAPIds.cs` constants from the config. *(Sinh hằng số id để tránh gõ sai.)*
- **No hard dependency**: compiles without RevenueCat. The adapter turns on automatically once the SDK is installed. *(Không phụ thuộc cứng: chưa có RevenueCat vẫn biên dịch, cài SDK là adapter tự bật.)*

---

## 3. Requirements (Yêu cầu)

| | |
|---|---|
| Unity | 2021.3 LTS or newer (tested on Unity 6). *(2021.3 LTS trở lên, đã test trên Unity 6.)* Recent RevenueCat SDK versions require 2022.3+. *(SDK RevenueCat mới cần 2022.3+.)* |
| RevenueCat Unity SDK | Recent versions (uses `Purchases.Configure` and the `PurchaseResult` callback; written against 11.x). Only needed for device builds. *(Bản mới, viết theo 11.x. Chỉ cần cho bản build lên thiết bị.)* |
| Platforms (Nền tảng) | iOS, Android (Google Play / Amazon). The Editor and other platforms use the Mock store. *(Editor và nền tảng khác dùng Mock store.)* |

---

## 4. Installation (Cài đặt)

### 4.1 Install TNGame IAP (Cài TNGame IAP)

**Option A: Git URL (recommended)** *(Cách A: Git URL, khuyến nghị)*
`Window ▸ Package Manager ▸ + ▸ Add package from git URL…`

```
https://github.com/thienkk25/TNGameIAP.git
```

Pin a version with a tag: `https://github.com/thienkk25/TNGameIAP.git#v1.0.0`. *(Cố định phiên bản bằng tag.)*

**Option B: manifest.json** *(Cách B: sửa manifest.json)* — add to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.tngame.iap": "https://github.com/thienkk25/TNGameIAP.git"
  }
}
```

**Option C: local copy** *(Cách C: bản sao local)* — clone the repo and use `Add package from disk…` → select `package.json`. *(Clone repo, chọn `package.json`.)*

### 4.2 Install the RevenueCat Unity SDK (Cài RevenueCat Unity SDK)

Pick one of the official methods in the [RevenueCat Unity docs](https://www.revenuecat.com/docs/getting-started/installation/unity). *(Chọn một trong các cách chính thức.)*

- **OpenUPM**: `openupm add com.revenuecat.purchases-unity`
- **Git URL**: `https://github.com/RevenueCat/purchases-unity.git?path=RevenueCat#11.2.0`
- **.unitypackage**: download `Purchases.unitypackage` from the [releases](https://github.com/RevenueCat/purchases-unity/releases). *(Tải từ trang releases.)*

The RevenueCat SDK relies on the External Dependency Manager. On Android, run `Assets ▸ External Dependency Manager ▸ Android Resolver ▸ Force Resolve`.
*(SDK RevenueCat dùng External Dependency Manager. Với Android hãy chạy Force Resolve.)*

TNGame IAP detects the SDK and adds the `TNGAME_IAP_REVENUECAT` scripting define for you, which compiles the RevenueCat adapter. If you need to run it by hand: `Tools ▸ TNGame IAP ▸ Re-detect RevenueCat SDK`.
*(TNGame IAP tự phát hiện SDK và thêm define `TNGAME_IAP_REVENUECAT` để biên dịch adapter. Chạy tay bằng menu Re-detect nếu cần.)*

> Without the SDK the package still compiles and uses the Mock store in the Editor, so you can build your shop before setting up RevenueCat.
> *(Chưa có SDK, package vẫn biên dịch và dùng Mock store trong Editor, nên bạn có thể làm shop trước khi cấu hình RevenueCat.)*

---

## 5. Quick start in 5 minutes (Bắt đầu nhanh trong 5 phút)

**Step 1. Create the config** *(Bước 1. Tạo config)*
`Tools ▸ TNGame IAP ▸ Settings` creates `Assets/Resources/TNGameIAPConfig.asset` with three example products:
*(Menu này tạo file config với 3 sản phẩm mẫu:)*

| Id | Type (Loại) | Gives (Trao) |
|---|---|---|
| `gems_100` | Consumable | 100 × `gem` |
| `remove_ads` | Non-Consumable | entitlement `no_ads` + 1 × `no_ads` |
| `vip_monthly` | Subscription | entitlement `vip` |

**Step 2. Paste your RevenueCat public API keys** *(Bước 2. Dán khoá API public của RevenueCat)*
Select `Assets/Resources/TNGameIAPConfig.asset` and fill `Apple Api Key` (`appl_…`) and `Google Api Key` (`goog_…`). Use the **public SDK keys**, never the secret key. Where to find them and how they work: [6.1 API keys](#61-api-keys-setup-cấu-hình-khoá-api).
*(Chọn file config, điền `Apple Api Key` và `Google Api Key`. Dùng khoá **public SDK**, không bao giờ dùng khoá secret. Lấy khoá ở đâu và cách hoạt động: xem mục 6.1.)*

> You can skip this step while you build the shop: the Editor uses the Mock store and never reads the keys.
> *(Có thể bỏ qua bước này khi đang làm shop: Editor dùng Mock store và không đọc khoá.)*

**Step 3. Edit the products** so the ids match App Store Connect / Google Play Console. Use `Apple Product Id` / `Google Product Id` if they differ per store.
*(Bước 3. Sửa sản phẩm cho khớp id trên App Store Connect / Google Play Console. Dùng `Apple Product Id` / `Google Product Id` nếu mỗi store một id.)*

**Step 4. Buy** *(Bước 4. Mua)*

```csharp
using TNGame.IAP;
using UnityEngine;

public class ShopPanel : MonoBehaviour
{
    // Hook this to your UI Button (Nối vào UI Button)
    public void OnClickBuyGems()
    {
        GameIAP.Buy("gems_100", result =>
        {
            if (result.IsSuccess)
                Debug.Log("Bought! Gems now: " + GameIAP.GetItem("gem"));   // Đã mua!
            else if (!result.IsCancelled)
                Debug.LogWarning("Purchase failed: " + result.Error);       // Mua lỗi
        });
    }
}
```

Press **Play**. In the Editor the Mock store answers after 0.5 s, so the purchase succeeds and 100 gems are added. That's it.
*(Bấm **Play**. Trong Editor, Mock store trả lời sau 0,5 giây, giao dịch thành công và cộng 100 kim cương. Xong.)*

> Tip: import the **Quick Start** sample (`Package Manager ▸ TNGame IAP ▸ Samples`) and drop `ShopExample` on any GameObject for a ready-made test shop.
> *(Mẹo: import sample **Quick Start** rồi gắn `ShopExample` vào GameObject bất kỳ để có shop test sẵn.)*

---

## 6. Store and RevenueCat setup (Cấu hình Store và RevenueCat)

1. **Create products in the stores** *(Tạo sản phẩm trên store)*
   - App Store Connect → *Monetization → In-App Purchases / Subscriptions*. Sign the Paid Apps agreement. *(Ký hợp đồng Paid Apps.)*
   - Google Play Console → *Monetize → Products → In-app products / Subscriptions* (needs an uploaded build with the BILLING permission; the RevenueCat SDK adds it). *(Cần upload một bản build có quyền BILLING; SDK RevenueCat tự thêm.)*
2. **RevenueCat dashboard** *(Bảng điều khiển RevenueCat)* → create a project, add an iOS app and an Android app (with App Store Connect API / Google service-account credentials). *(Tạo project, thêm app iOS và Android cùng thông tin xác thực.)*
3. **Products** → import the store products. *(Import sản phẩm từ store.)*
4. **Entitlements** → create e.g. `vip` and `no_ads`, and attach the matching products. These ids must equal `Entitlement Id` in `IAPConfig`. *(Tạo quyền lợi `vip`, `no_ads` và gắn sản phẩm. Id phải trùng `Entitlement Id` trong `IAPConfig`.)*
5. **Offerings** (optional, for paywalls and A/B tests) → create a `default` offering with packages. *(Tuỳ chọn, cho paywall và A/B test.)*
6. **API keys** → copy the public `appl_` / `goog_` keys into `IAPConfig`, step by step in [6.1](#61-api-keys-setup-cấu-hình-khoá-api). *(Sao chép khoá public vào `IAPConfig`, chi tiết ở mục 6.1.)*

Mapping between RevenueCat and `IAPConfig` *(Liên hệ giữa RevenueCat và `IAPConfig`)*:

| RevenueCat | IAPConfig |
|---|---|
| Product identifier (store id) | `id` or `appleProductId` / `googleProductId` |
| Entitlement identifier | `entitlementId` |
| (no equivalent / không có) | `rewards` (inventory items given by the game · vật phẩm game trao) |
| Offering / Package | `GameIAP.GetOfferings` / `GameIAP.BuyPackage` |

> Google subscriptions are reported as `productId:basePlanId`. TNGame IAP matches them to `productId` automatically.
> *(Gói đăng ký Google có dạng `productId:basePlanId`; TNGame IAP tự khớp với `productId`.)*

### 6.1 API keys setup (Cấu hình khoá API)

#### Which key goes where (Khoá nào để ở đâu)

There are two kinds of credentials. Only the **public SDK keys** go into Unity.
*(Có hai loại thông tin xác thực. Chỉ **khoá public SDK** được đưa vào Unity.)*

| Credential (Thông tin) | Looks like (Dạng) | Where it goes (Để ở đâu) |
|---|---|---|
| RevenueCat public SDK key for iOS *(khoá public iOS)* | `appl_xxxxxxxx` | `IAPConfig ▸ Apple Api Key` |
| RevenueCat public SDK key for Google Play *(khoá public Google Play)* | `goog_xxxxxxxx` | `IAPConfig ▸ Google Api Key` |
| RevenueCat public SDK key for Amazon *(khoá public Amazon)* | `amzn_xxxxxxxx` | `IAPConfig ▸ Amazon Api Key` + tick `Use Amazon` |
| RevenueCat **secret** key *(khoá **secret**)* | `sk_xxxxxxxx` | **Never in the game.** Only on your own server (REST API, see 12.3). *(**Không bao giờ để trong game.** Chỉ để trên server của bạn.)* |
| App Store Connect In-App Purchase key (`.p8`), shared secret *(khoá IAP của App Store Connect)* | file / text | RevenueCat dashboard ▸ your iOS app. **Not in Unity.** *(Dashboard RevenueCat ▸ app iOS. **Không để trong Unity.**)* |
| Google Play service account (`.json`) *(tài khoản dịch vụ Google Play)* | JSON file | RevenueCat dashboard ▸ your Android app. **Not in Unity.** *(Dashboard RevenueCat ▸ app Android. **Không để trong Unity.**)* |

Public SDK keys are designed to ship inside the app, so it is fine to commit `TNGameIAPConfig.asset` to git. A secret key in a build can be extracted by anyone, so never paste an `sk_` key into the config.
*(Khoá public được thiết kế để nằm trong app, nên commit `TNGameIAPConfig.asset` lên git là bình thường. Khoá secret mà nằm trong bản build thì ai cũng lấy ra được, nên tuyệt đối không dán khoá `sk_` vào config.)*

#### Step 1. Get the keys from RevenueCat (Bước 1. Lấy khoá từ RevenueCat)

1. Sign in to [app.revenuecat.com](https://app.revenuecat.com) and open your project. *(Đăng nhập và mở project.)*
2. Make sure the project has one app per store: an **App Store** app (with your iOS Bundle ID) and a **Play Store** app (with your Android package name). Each app has its own public key. *(Project phải có mỗi store một app: app App Store (Bundle ID iOS) và app Play Store (package name Android). Mỗi app có khoá public riêng.)*
3. Open **Project settings ▸ API keys**. Under the public app-specific keys, copy the key of the App Store app (`appl_…`) and of the Play Store app (`goog_…`). *(Mở Project settings ▸ API keys, sao chép khoá public của app App Store và app Play Store.)*

> The Bundle ID / package name registered in RevenueCat must match `Player Settings ▸ Other Settings ▸ Bundle Identifier` of your Unity build, otherwise purchases fail with a credentials error.
> *(Bundle ID / package name trên RevenueCat phải trùng `Player Settings ▸ Bundle Identifier` của bản build Unity, nếu không giao dịch sẽ báo lỗi credentials.)*

#### Step 2. Paste them into Unity (Bước 2. Dán vào Unity)

1. `Tools ▸ TNGame IAP ▸ Settings` (selects `Assets/Resources/TNGameIAPConfig.asset`). *(Mở file config.)*
2. In the Inspector, under **RevenueCat API keys**, paste `Apple Api Key` and `Google Api Key`. *(Dán khoá vào mục RevenueCat API keys trong Inspector.)*
3. Building for the Amazon Appstore? Paste `Amazon Api Key` and tick `Use Amazon`. *(Build cho Amazon thì dán khoá Amazon và tick `Use Amazon`.)*
4. Check the warnings at the bottom of the Inspector. It flags empty keys and keys with the wrong prefix (for example a secret `sk_` key). *(Xem cảnh báo cuối Inspector: báo khoá trống hoặc sai tiền tố, ví dụ dán nhầm khoá secret `sk_`.)*

Only one key is used per build: *(Mỗi bản build chỉ dùng một khoá:)*

| Build target (Nền tảng) | Key used (Khoá được dùng) |
|---|---|
| iOS | `Apple Api Key` |
| Android | `Google Api Key`, or `Amazon Api Key` when `Use Amazon` is on *(hoặc khoá Amazon khi bật `Use Amazon`)* |
| Unity Editor (Play mode) | none: the Mock store is used *(không dùng khoá nào, chạy Mock store)* |

You only need the key of the platform you ship. An iOS-only game can leave `Google Api Key` empty. *(Chỉ cần khoá của nền tảng bạn phát hành. Game chỉ có iOS thì để trống khoá Google.)*

#### Step 3. Check that it works (Bước 3. Kiểm tra)

1. Set `Log Level` to `Verbose` and build to a device. *(Đặt `Log Level` = `Verbose` rồi build lên máy.)*
2. In Xcode / `adb logcat`, look for: *(Tìm dòng log:)*
   ```
   [TNGame.IAP] Ready with store 'RevenueCat', user $RCAnonymousID:...
   ```
3. Your shop should now show real localized prices (`GameIAP.GetPrice`). If it shows `...`, see the table below. *(Shop phải hiện giá thật. Nếu vẫn là `...` xem bảng dưới.)*

| Log / error (Lỗi) | Cause (Nguyên nhân) |
|---|---|
| `RevenueCat API key for this platform is empty in IAPConfig.` | The key for the platform you built is empty. *(Khoá của nền tảng đang build bị trống.)* |
| `Credentials issue` / `InvalidCredentials` (`IAPErrorCode.Configuration`, native code 11) | Wrong key, a key from another project/app, a secret key, or a Bundle ID that differs from RevenueCat. *(Sai khoá, khoá của project/app khác, khoá secret, hoặc Bundle ID khác RevenueCat.)* |
| `RevenueCat adapter is not available` | The RevenueCat SDK is not installed, so the key is never used. See 4.2. *(Chưa cài SDK RevenueCat, xem 4.2.)* |
| `Store did not return product '...'` | The key is fine; the product is missing or not approved in the store / RevenueCat. *(Khoá đúng, nhưng sản phẩm chưa có hoặc chưa được duyệt.)* |

#### Set keys from code (Đặt khoá bằng code)

If you build the config from code (8.12): *(Nếu dựng config bằng code:)*

```csharp
var config = IAPConfig.Create()
    .WithApiKeys(apple: "appl_XXXXXXXX", google: "goog_XXXXXXXX");
// Amazon build (bản Amazon): .WithAmazon("amzn_XXXXXXXX")
GameIAP.Initialize(config);
```

#### Different keys for development and production (Khoá riêng cho dev và production)

If you use a separate RevenueCat project for testing, turn off `Auto Initialize` and swap the keys on a **copy** of the asset before initializing. Editing the asset itself in Play mode would save the change into the file.
*(Nếu dùng một project RevenueCat riêng để test, tắt `Auto Initialize` và đổi khoá trên **bản sao** của asset trước khi khởi tạo. Sửa thẳng asset trong Play mode sẽ ghi đè vào file.)*

```csharp
var config = Object.Instantiate(Resources.Load<IAPConfig>(IAPConfig.ResourcesPath));
#if DEVELOPMENT_BUILD
config.WithApiKeys("appl_DEV_XXXX", "goog_DEV_XXXX");
#endif
GameIAP.Initialize(config);
```

---

## 7. Configuration reference (Tham chiếu cấu hình)

`IAPConfig` (`Assets/Resources/TNGameIAPConfig.asset`):

| Field (Trường) | Default (Mặc định) | Description (Mô tả) |
|---|---|---|
| `appleApiKey` | – | RevenueCat public key for iOS (`appl_…`). *(Khoá public iOS.)* |
| `googleApiKey` | – | RevenueCat public key for Google Play (`goog_…`). *(Khoá public Google Play.)* |
| `amazonApiKey` / `useAmazon` | – / off | Build for the Amazon Appstore. *(Build cho Amazon Appstore.)* |
| `autoInitialize` | on | Initialize after the first scene loads. Turn off to call `GameIAP.Initialize` yourself (e.g. after login / GDPR consent). *(Tự khởi tạo sau scene đầu. Tắt nếu muốn tự gọi, ví dụ sau đăng nhập / đồng ý GDPR.)* |
| `storeMode` | Auto | `Auto`: Editor uses Mock, devices use RevenueCat. `RevenueCat`: always RevenueCat. `Mock`: always Mock (blocked in release builds). *(Auto: Editor dùng Mock, thiết bị dùng RevenueCat. Mock bị chặn ở bản release.)* |
| `logLevel` | Warning | `None` … `Verbose`. Also sets the RevenueCat log level. *(Cũng đặt mức log của RevenueCat.)* |
| `vipEntitlementId` | `vip` | Entitlement used by `GameIAP.IsVip`. *(Quyền lợi dùng cho `GameIAP.IsVip`.)* |
| `enableSignatureVerification` | on | RevenueCat *Informational* entitlement verification. *(Bật xác minh chữ ký phản hồi.)* |
| `rejectFailedVerification` | on | Do not deliver when verification **failed**. *(Không trao khi xác minh thất bại.)* |
| `validationTimeoutSeconds` | 15 | Max wait for each custom validator. *(Thời gian chờ tối đa cho mỗi validator tuỳ chỉnh.)* |
| `recoverUnprocessedTransactions` | on | Grant consumables that were paid but not delivered. *(Trao lại vật phẩm đã trả tiền nhưng chưa trao.)* |
| `mock.outcome` | Success | Result of Mock purchases: Success / Cancelled / Failed / Pending / NetworkError. *(Kết quả mua giả lập.)* |
| `mock.responseDelaySeconds` | 0.5 | Fake latency. *(Độ trễ giả lập.)* |
| `mock.subscriptionDurationMinutes` | 43200 (30 days) | Mock subscription length. *(Thời hạn gói đăng ký giả lập.)* |
| `mock.persistPurchases` | on | Keep Mock purchases between play sessions. *(Giữ giao dịch giả lập giữa các lần chạy.)* |
| `products` | 3 samples | See below. *(Xem bên dưới.)* |

**Product fields** *(Trường của sản phẩm)*:

| Field (Trường) | Description (Mô tả) |
|---|---|
| `id` | Id used in game code (`GameIAP.Buy(id)`), and the store id when no override is set. *(Id dùng trong code game, và là id store nếu không ghi đè.)* |
| `type` | `Consumable` (buy many times), `NonConsumable` (once, forever), `Subscription` (auto-renewing). *(Tiêu hao / vĩnh viễn / đăng ký tự gia hạn.)* |
| `appleProductId` / `googleProductId` | Optional per-store id. *(Id riêng cho từng store, tuỳ chọn.)* |
| `entitlementId` | RevenueCat entitlement unlocked by this product (Non-Consumable / Subscription). *(Quyền lợi RevenueCat mà sản phẩm mở khoá.)* |
| `rewards` | Items added to the inventory per purchase, e.g. `gem × 100`. *(Vật phẩm cộng vào kho mỗi lần mua.)* |
| `mockPrice` | Price label used by the Mock store. *(Giá hiển thị cho Mock store.)* |

The inspector shows live problems (duplicate ids, secret keys, missing entitlement…) and a **Generate IAPIds.cs** button:
*(Inspector hiện lỗi cấu hình ngay lập tức, và có nút **Generate IAPIds.cs**:)*

```csharp
using TNGame.IAP.Generated;
GameIAP.Buy(IAPProducts.Gems100);
GameIAP.GetItem(IAPItems.Gem);
GameIAP.HasEntitlement(IAPEntitlements.NoAds);
```

---

## 8. Usage examples (Ví dụ sử dụng)

### 8.1 Buy (Mua) — callback

```csharp
GameIAP.Buy("gems_100", result =>
{
    switch (result.Status)
    {
        case PurchaseStatus.Success:
            // Rewards are ALREADY in the inventory. Just show feedback.
            // (Phần thưởng ĐÃ được cộng vào kho, chỉ cần hiển thị thông báo.)
            foreach (var r in result.GrantedRewards) Debug.Log($"+{r.amount} {r.itemId}");
            break;

        case PurchaseStatus.Cancelled:
            break; // player closed the sheet, show nothing (người chơi đóng màn hình thanh toán, không cần báo)

        case PurchaseStatus.Pending:
            ShowMessage("Waiting for approval… (Đang chờ duyệt…)"); // Ask to Buy / cash payment; delivered automatically later (sẽ tự trao sau)
            break;

        case PurchaseStatus.AlreadyOwned:
            ShowMessage("You already own this. (Bạn đã sở hữu.)");
            break;

        default: // Failed, ValidationFailed, NotInitialized, ProductNotFound, PurchaseInProgress
            ShowMessage("Purchase failed (Mua thất bại): " + result.Error?.Message);
            break;
    }
});
```

### 8.2 Buy (Mua) — async / await

```csharp
public async void OnClickBuyVip()
{
    var result = await GameIAP.BuyAsync("vip_monthly");
    if (result.IsSuccess) OpenVipWelcomePopup();   // mở popup chào mừng VIP
}
```

### 8.3 Buy (Mua) — no code with `IAPBuyButton`

1. Add **IAP Buy Button** to your UI Button. *(Thêm component **IAP Buy Button** vào UI Button.)*
2. Set `Product Id` = `gems_100`. *(Đặt `Product Id`.)*
3. `Button.onClick` → `IAPBuyButton.Buy`.
4. `On Price (String)` → `Text.text` / `TMP_Text.text` to show the localized price. *(Hiển thị giá đã bản địa hoá.)*
5. Optional: `On Busy (Bool)` → disable the button, `On Owned (Bool)` → show an "Owned" tick, `On Success` / `On Failed`. *(Tuỳ chọn: khoá nút khi đang mua, hiện dấu "Đã sở hữu"…)*

### 8.4 Global events (Sự kiện toàn cục)

```csharp
void OnEnable()
{
    GameIAP.PurchaseCompleted += OnPurchase;          // every purchase, restore and recovery (mọi giao dịch)
    GameIAP.InventoryChanged  += OnItemChanged;       // (itemId, newBalance)
    GameIAP.EntitlementsChanged += _ => RefreshVipUI();
    GameIAP.ProductsUpdated   += _ => RefreshPrices();
}
void OnDisable() { /* unsubscribe (huỷ đăng ký) */ }

void OnPurchase(PurchaseResult r)
{
    if (r.IsSuccess) Analytics.Log("iap_success", r.ProductId, r.TransactionId);
}
```

### 8.5 Prices (Giá)

```csharp
priceLabel.text = GameIAP.GetPrice("gems_100", fallback: "...");   // "$0.99", "25.000 ₫"
ProductInfo info = GameIAP.GetProduct("gems_100");                 // Title, Description, Price, CurrencyCode
```

### 8.6 VIP and entitlements (VIP và quyền lợi)

```csharp
if (GameIAP.IsVip) coinMultiplier = 2;                       // IAPConfig.vipEntitlementId
if (GameIAP.HasEntitlement("no_ads")) ads.HideBanner();

EntitlementStatus vip = GameIAP.GetEntitlement("vip");
if (vip != null && vip.IsActive)
{
    TimeSpan? left = vip.TimeRemaining(DateTime.UtcNow);      // null = lifetime (vĩnh viễn)
    bool renews   = vip.WillRenew;
    bool trial    = vip.PeriodType == "TRIAL";
}

GameIAP.RefreshEntitlements();   // force a sync, e.g. when the shop opens (đồng bộ lại, ví dụ khi mở shop)
```

No code: add **IAP Entitlement Gate** (empty id = VIP) and fill `Show When Active` (VIP badge) / `Show When Inactive` (banner ad, "Go VIP" button).
*(Không cần code: thêm **IAP Entitlement Gate** (để trống id = VIP), điền `Show When Active` (huy hiệu VIP) / `Show When Inactive` (banner, nút "Lên VIP").)*

### 8.7 Inventory (Kho đồ)

```csharp
long gems = GameIAP.GetItem("gem");
bool ok   = GameIAP.TrySpendItem("gem", 50);      // false if not enough (false nếu không đủ)
GameIAP.AddItem("gem", 10);                       // daily reward, quest… (thưởng hằng ngày, nhiệm vụ…)
bool noAds = GameIAP.OwnsProduct("remove_ads");   // non-consumable delivered (đã sở hữu sản phẩm vĩnh viễn)
```

Inventory is stored in `PlayerPrefs` by default. For cloud save, see [12.2](#122-custom-storage-lưu-trữ-tuỳ-chỉnh); to use your own wallet instead, see [12.1](#121-use-your-own-economy-dùng-hệ-thống-kinh-tế-riêng).
*(Kho đồ mặc định lưu bằng `PlayerPrefs`. Muốn lưu cloud xem 12.2; muốn dùng ví riêng xem 12.1.)*

### 8.8 Restore purchases (Khôi phục giao dịch)

Apple **requires** a Restore button when you sell non-consumables or subscriptions. *(Apple **bắt buộc** có nút Khôi phục khi bán sản phẩm vĩnh viễn hoặc đăng ký.)*

```csharp
public void OnClickRestore()
{
    GameIAP.Restore(result =>
    {
        if (result.IsSuccess)
            ShowMessage($"Restored {result.Restored.Count} item(s), {result.ActiveEntitlements.Count} active subscription(s).");
        else
            ShowMessage("Restore failed (Khôi phục lỗi): " + result.Error.Message);
    });
}
```

Or use the **IAP Restore Button** component. *(Hoặc dùng component **IAP Restore Button**.)*

### 8.9 Offerings and paywalls (Offerings và paywall)

```csharp
using System.Linq;

GameIAP.GetOfferings((offerings, error) =>
{
    var current = offerings.FirstOrDefault(o => o.IsCurrent);
    if (current == null) return;
    foreach (var package in current.Packages)
        CreatePaywallRow(package.Id, package.Product.Title, package.Product.PriceString);
});

// Buy a package (Mua một package)
GameIAP.BuyPackage("default", "$rc_monthly", result => { /* same PurchaseResult (giống Buy) */ });
```

### 8.10 Accounts: log in / log out (Tài khoản: đăng nhập / đăng xuất)

Anonymous ids work out of the box. If your game has accounts, log in so purchases follow the player across devices.
*(Mặc định dùng id ẩn danh. Nếu game có tài khoản, hãy đăng nhập để giao dịch theo người chơi giữa các thiết bị.)*

```csharp
GameIAP.LogIn(myBackendUserId, ok => Debug.Log("RevenueCat user: " + GameIAP.AppUserId));
GameIAP.LogOut();
```

Or pass the id at start: `GameIAP.Initialize(config, ok => {}, appUserId: myBackendUserId);` (with `autoInitialize` off). *(Hoặc truyền id khi khởi tạo, nhớ tắt `autoInitialize`.)*

### 8.11 Manual initialization (Khởi tạo thủ công)

```csharp
// autoInitialize = false
GameIAP.Initialize(ok => Debug.Log("IAP ready: " + ok));
// or (hoặc)
bool ok = await GameIAP.InitializeAsync();

// Run code once IAP is ready, whenever that is (Chạy code khi IAP sẵn sàng)
GameIAP.WhenReady(() => shopButton.interactable = true);
```

### 8.12 Configuration from code (Cấu hình bằng code)

```csharp
var config = IAPConfig.Create()
    .WithApiKeys("appl_XXXX", "goog_XXXX")
    .WithVipEntitlement("vip")
    .AddConsumable("gems_100", new Reward("gem", 100))
    .AddConsumable("starter_pack", new Reward("gem", 500), new Reward("coin", 5000))
    .AddNonConsumable("remove_ads", "no_ads", new Reward("no_ads", 1))
    .AddSubscription("vip_monthly", "vip")
    .AddSubscription("vip_yearly", "vip");

GameIAP.Initialize(config);
```

---

## 9. How a purchase flows (Luồng xử lý một giao dịch)

```
GameIAP.Buy("gems_100")
  │
  ├─ checks: initialized? product exists? another purchase running? already owned?
  │  (kiểm tra: đã khởi tạo? có sản phẩm? đang có giao dịch khác? đã sở hữu?)
  │
  ├─ Purchase ─────► RevenueCat.PurchaseProduct ─► StoreKit / Play Billing (payment sheet · màn hình thanh toán)
  │                   RevenueCat validates the receipt with Apple/Google on its servers
  │                   (RevenueCat xác minh hoá đơn với Apple/Google trên server)
  │
  ├─ Entitlements ─► updated from the returned CustomerInfo, cached locally (cập nhật và cache)
  │
  ├─ Validation ───► built-in check ► your validators (in order, with timeout)
  │                   (kiểm tra có sẵn ► các validator của bạn, theo thứ tự, có timeout)
  │                   rejected → ValidationFailed, nothing granted (từ chối → không trao gì)
  │
  ├─ Inventory ────► ledger says "already delivered"? → skip  (sổ ghi đã trao? → bỏ qua)
  │                   else add rewards + write ledger in ONE save (cộng thưởng + ghi sổ trong MỘT lần lưu)
  │
  └─ callback(PurchaseResult) + GameIAP.PurchaseCompleted
```

**Guarantees** *(Cam kết)*

- **Never twice** *(Không trao trùng)*: consumables are keyed by transaction id, non-consumables by product id. *(Vật phẩm tiêu hao theo transaction id, sản phẩm vĩnh viễn theo product id.)*
- **Never lost** *(Không mất)*: if the app dies between payment and delivery, or a validator times out, or a pending payment is approved later, the purchase is delivered on the next CustomerInfo sync (on start, on `RefreshEntitlements`, or when RevenueCat pushes an update), with `Source = Recovered`. Only transactions made after the ledger was created on this device are recovered, so a reinstall does not re-grant old consumables.
  *(Nếu app tắt giữa lúc thanh toán và trao thưởng, validator quá thời gian, hoặc thanh toán chờ được duyệt sau, giao dịch sẽ được trao ở lần đồng bộ kế tiếp với `Source = Recovered`. Chỉ giao dịch sau khi sổ được tạo trên máy mới được trao lại, nên cài lại app không trao lại vật phẩm cũ.)*
- **Non-consumables** are re-delivered from RevenueCat on any device of the same user, via Restore or automatically on sync. *(Sản phẩm vĩnh viễn được trao lại trên mọi thiết bị của cùng người dùng.)*

`PurchaseStatus` values *(Các giá trị `PurchaseStatus`)*:

| Status | Meaning (Ý nghĩa) | Suggested UI (Gợi ý UI) |
|---|---|---|
| `Success` | Paid, validated, delivered. *(Đã thanh toán, xác minh, trao.)* | Celebrate. *(Chúc mừng.)* |
| `Cancelled` | Player closed the sheet. *(Người chơi huỷ.)* | Nothing. *(Không làm gì.)* |
| `Pending` | Waiting for approval or cash payment. *(Chờ duyệt / trả tiền mặt.)* | "We'll deliver when approved." *(Sẽ trao khi được duyệt.)* |
| `AlreadyOwned` | Already owns it. *(Đã sở hữu.)* | Suggest Restore. *(Gợi ý Khôi phục.)* |
| `Failed` | Store / network error, see `Error`. *(Lỗi store / mạng.)* | Retry message. *(Thông báo thử lại.)* |
| `ValidationFailed` | A validator rejected the transaction. *(Validator từ chối.)* | Contact support. *(Liên hệ hỗ trợ.)* |
| `NotInitialized` | Called before init finished. *(Gọi trước khi khởi tạo xong.)* | Use `WhenReady`. |
| `ProductNotFound` | Id not in `IAPConfig` / store. *(Id không có trong config / store.)* | Fix config. *(Sửa config.)* |
| `PurchaseInProgress` | Another purchase is running. *(Đang có giao dịch khác.)* | Disable buttons while `GameIAP.IsPurchasing`. *(Khoá nút khi đang mua.)* |

---

## 10. Testing (Kiểm thử)

### 10.1 In the Editor with the Mock store (Trong Editor với Mock store)

With `storeMode = Auto`, the Editor always uses the Mock store, which is fake and free. Change `mock.outcome` in the config to test each case. *(Trong Editor luôn dùng Mock store, giao dịch giả và miễn phí. Đổi `mock.outcome` để test từng tình huống.)*

```csharp
// From a debug menu (Từ menu debug)
var mock = (MockStoreProvider)GameIAP.Manager.Store;
mock.NextOutcome = MockOutcome.Pending;        // only the next purchase (chỉ lần mua kế tiếp)
mock.SimulateExternalPurchase("gems_100");     // test recovery (test trao lại giao dịch bị sót)
mock.ExpireSubscriptions();                    // test VIP expiry (test hết hạn VIP)
mock.ClearPurchases();
```

`Tools ▸ TNGame IAP ▸ Clear Local IAP Data (Editor)` wipes the local inventory, ledger, cache and Mock purchases. *(Xoá dữ liệu IAP local.)*

### 10.2 On devices (Trên thiết bị)

- **iOS**: use a Sandbox tester (Settings ▸ App Store ▸ Sandbox Account) or a StoreKit Configuration file. Sandbox subscriptions renew quickly (1 month ≈ 5 min). *(Dùng tài khoản Sandbox; gói tháng gia hạn khoảng 5 phút.)*
- **Android**: upload to an internal testing track, add license testers in Play Console, and install from the Play Store link. *(Upload lên internal testing, thêm license tester, cài từ link Play Store.)*
- Set `logLevel = Verbose` to see TNGame and RevenueCat logs. Sandbox purchases appear in the RevenueCat dashboard with *View sandbox data* on. *(Bật Verbose để xem log; giao dịch sandbox hiện trên dashboard khi bật "View sandbox data".)*

### 10.3 Unit tests (Kiểm thử đơn vị)

The package ships Edit Mode tests covering buy, cancel, pending, ownership, subscription expiry, validation, recovery, restore, persistence, offline cache and offerings. To run them, add the package to `testables` in `Packages/manifest.json` and open `Window ▸ General ▸ Test Runner`.
*(Package có sẵn test Edit Mode. Để chạy, thêm package vào `testables` rồi mở Test Runner.)*

```json
"testables": ["com.tngame.iap"]
```

---

## 11. API reference (Tham chiếu API)

### `GameIAP` (static · tĩnh)

| Member | Description (Mô tả) |
|---|---|
| `Initialize(Action<bool>)`, `Initialize(IAPConfig, Action<bool>, string appUserId)`, `InitializeAsync()` | Start the system. *(Khởi động hệ thống.)* |
| `WhenReady(Action)` | Run now or after init. *(Chạy ngay hoặc sau khi khởi tạo.)* |
| `State`, `IsInitialized`, `Config`, `Manager`, `AppUserId` | Status. *(Trạng thái.)* |
| `Buy(id, cb)`, `BuyAsync(id)` | Purchase. *(Mua.)* |
| `BuyPackage(offeringId, packageId, cb)`, `GetOfferings(cb)` | RevenueCat offerings. |
| `Restore(cb)`, `RestoreAsync()` | Restore purchases. *(Khôi phục.)* |
| `IsPurchasing` | A purchase is running. *(Đang mua.)* |
| `GetProduct(id)`, `Products`, `GetPrice(id, fallback)` | Localized product info. *(Thông tin sản phẩm.)* |
| `IsVip`, `HasEntitlement(id)`, `GetEntitlement(id)`, `RefreshEntitlements(cb)` | Entitlements. *(Quyền lợi.)* |
| `GetItem`, `HasItem`, `AddItem`, `TrySpendItem`, `OwnsProduct` | Inventory. *(Kho đồ.)* |
| `AddValidator(IPurchaseValidator)` | Extra validation. *(Xác minh bổ sung.)* |
| `LogIn(userId, cb)`, `LogOut(cb)` | Identity. *(Định danh.)* |
| Events: `Initialized`, `InitializeFailed`, `PurchaseCompleted`, `InventoryChanged`, `EntitlementsChanged`, `ProductsUpdated` | Global events (kept across re-init). *(Sự kiện toàn cục.)* |

### Services (Dịch vụ) — `GameIAP.Purchase / Validation / Inventory / Entitlements`

| Service | Members |
|---|---|
| `PurchaseService` | `Buy`, `BuyPackage`, `Restore`, `IsPurchasing`, events `PurchaseStarted`, `PurchaseCompleted` |
| `ValidationService` | `AddValidator`, `RemoveValidator`, `ClearValidators`, `UseBuiltInValidator` |
| `InventoryService` | `Get`, `Has`, `Add`, `TrySpend`, `Set`, `All`, `OwnsProduct`, `RewardHandler`, `ResetLocalData`, events `ItemChanged`, `RewardGranted` |
| `EntitlementService` | `IsActive`, `IsVip`, `Get`, `All`, `Active`, `LastSyncUtc`, `IsFromCache`, `CheckExpirations`, `ClearCache`, events `Changed`, `EntitlementChanged` |

### Main types (Kiểu dữ liệu chính)

`PurchaseResult` (`Status`, `Source`, `Product`, `ProductId`, `StoreProductId`, `TransactionId`, `GrantedRewards`, `Error`, `IsSuccess`, `IsCancelled`) · `RestoreResult` · `ProductInfo` · `EntitlementStatus` · `OfferingInfo` / `PackageInfo` · `IAPError` (`Code`, `Message`, `NativeCode`, `NativeMessage`) · `CustomerSnapshot`.

---

## 12. Advanced (Nâng cao)

### 12.1 Use your own economy (Dùng hệ thống kinh tế riêng)

If your game already has a wallet / save system, route rewards there. The built-in balances are then left untouched, but the exactly-once ledger still applies.
*(Nếu game đã có ví / hệ thống save, chuyển thưởng vào đó. Kho có sẵn sẽ không bị đụng tới, nhưng sổ trao đúng một lần vẫn hoạt động.)*

```csharp
public class MyEconomy : IRewardHandler
{
    public void Grant(RewardGrant g)
    {
        Wallet.Add(g.ItemId, g.Amount);   // your code (code của bạn)
        SaveSystem.Save();
    }
}

GameIAP.WhenReady(() => GameIAP.Inventory.RewardHandler = new MyEconomy());
```

### 12.2 Custom storage (Lưu trữ tuỳ chỉnh)

```csharp
public class CloudStorage : IIAPStorage
{
    public string GetString(string key, string def = null) => MyCloudSave.Get(key, def);
    public void SetString(string key, string value)        => MyCloudSave.Set(key, value);
    public void DeleteKey(string key)                      => MyCloudSave.Delete(key);
    public void Save()                                     => MyCloudSave.Flush();
}

// autoInitialize = false
var config  = Resources.Load<IAPConfig>(IAPConfig.ResourcesPath);
var store   = StoreProviderRegistry.Create(StoreProviderRegistry.RevenueCat);   // or Mock in the Editor (hoặc Mock trong Editor)
GameIAP.Initialize(new IAPManager(config, store, new CloudStorage()));
```

### 12.3 Server-side validation (Xác minh phía server)

RevenueCat already validates every receipt with Apple/Google. For high-value economies you can additionally ask **your** backend, which calls the RevenueCat REST API with the **secret** key (`GET /v1/subscribers/{app_user_id}`) and confirms the transaction. A full example is in `Samples~/QuickStart/CustomServerValidator.cs`.
*(RevenueCat đã xác minh mọi hoá đơn với Apple/Google. Nếu kinh tế game có giá trị cao, bạn có thể hỏi thêm server **của bạn**, server này gọi RevenueCat REST API bằng khoá **secret** để xác nhận. Ví dụ đầy đủ trong sample.)*

```csharp
GameIAP.WhenReady(() => GameIAP.AddValidator(new CustomServerValidator("https://api.mygame.com/iap/verify")));
```

Validators run in order and must call `done` exactly once. A rejection or timeout means **no delivery now**; the transaction is retried on the next sync, so a temporary server outage never loses a purchase.
*(Validator chạy theo thứ tự và phải gọi `done` đúng một lần. Từ chối hoặc quá thời gian thì **chưa trao**; giao dịch được thử lại ở lần đồng bộ sau, nên server tạm lỗi cũng không làm mất giao dịch.)*

> For the strongest protection, grant consumables on your server from RevenueCat **webhooks** and treat the client inventory as a cache.
> *(Bảo vệ mạnh nhất: trao vật phẩm trên server qua **webhook** của RevenueCat, coi kho ở client là cache.)*

### 12.4 Custom store provider (Store provider tuỳ chỉnh)

Implement `IStoreProvider` (e.g. for a web/PC store) and register it, or pass it to `new IAPManager(config, myProvider)`.
*(Cài đặt `IStoreProvider`, ví dụ cho store web/PC, rồi đăng ký hoặc truyền vào `IAPManager`.)*

```csharp
StoreProviderRegistry.Register("Steam", () => new MySteamProvider());
GameIAP.Initialize(new IAPManager(config, StoreProviderRegistry.Create("Steam")));
```

### 12.5 Existing RevenueCat `Purchases` object (Đã có object `Purchases` sẵn)

If your scene already contains a configured RevenueCat `Purchases` component, TNGame IAP reuses it (and keeps forwarding to its listener) instead of creating a new one.
*(Nếu scene đã có component `Purchases` của RevenueCat, TNGame IAP dùng lại nó (và vẫn chuyển tiếp cho listener cũ) thay vì tạo mới.)*

---

## 13. Troubleshooting / FAQ (Xử lý sự cố / Hỏi đáp)

| Problem (Vấn đề) | Fix (Cách xử lý) |
|---|---|
| `No IAPConfig found at Resources/TNGameIAPConfig` | Run `Tools ▸ TNGame IAP ▸ Settings`. The asset must be exactly `Assets/Resources/TNGameIAPConfig.asset`. *(Chạy menu Settings; asset phải đúng đường dẫn này.)* |
| `RevenueCat adapter is not available` on device | Install the RevenueCat SDK, then `Tools ▸ TNGame IAP ▸ Re-detect RevenueCat SDK` and check the `TNGAME_IAP_REVENUECAT` define in Player Settings. *(Cài SDK, chạy Re-detect, kiểm tra define.)* |
| Price stays "…" / `Store did not return product` | The id differs from the store, the product is not approved/active, the Paid Apps agreement is missing (iOS), or the build was not installed from Play (Android). *(Sai id, sản phẩm chưa duyệt, thiếu hợp đồng Paid Apps, hoặc không cài từ Play.)* |
| `Credentials issue` / invalid API key | Use the **public** `appl_` / `goog_` key of the right app. *(Dùng khoá **public** đúng app.)* |
| VIP not active after buying | `entitlementId` must match the RevenueCat entitlement **and** the product must be attached to it in the dashboard. *(Id quyền lợi phải trùng **và** sản phẩm phải được gắn vào quyền lợi đó.)* |
| Compile errors after removing RevenueCat | The define is removed automatically; if not, delete `TNGAME_IAP_REVENUECAT` from Player Settings ▸ Scripting Define Symbols. *(Define tự gỡ; nếu không, xoá tay.)* |
| Mock purchases in a release build | Blocked on purpose. Set `storeMode` to `Auto` or `RevenueCat`. *(Cố ý chặn. Đặt `storeMode` về Auto hoặc RevenueCat.)* |
| Domain reload disabled | Supported: statics reset on `SubsystemRegistration`. *(Được hỗ trợ.)* |

**Is it safe against cheating?** *(Có chống gian lận không?)* RevenueCat validates receipts server-side and the package can reject responses whose signature verification failed. The local inventory lives on the device, though, so for competitive or high-value economies add server validation (12.3) or grant on your server with webhooks.
*(RevenueCat xác minh hoá đơn trên server, package từ chối phản hồi có chữ ký sai. Tuy nhiên kho đồ local nằm trên máy, nên với kinh tế giá trị cao hãy thêm xác minh server (12.3) hoặc trao qua webhook.)*

**Do I need to call `Initialize`?** *(Có cần gọi `Initialize` không?)* No, as long as `autoInitialize` is on. Use `GameIAP.WhenReady` to wait for it. *(Không, nếu bật `autoInitialize`; dùng `WhenReady` để chờ.)*

---

## 14. Package layout (Cấu trúc package)

```
com.tngame.iap
├── package.json
├── Runtime/                         TNGame.IAP.asmdef (no dependencies · không phụ thuộc)
│   ├── GameIAP.cs                   static facade (facade tĩnh)
│   ├── Core/                        IAPManager, IAPConfig, ProductDefinition, models, storage, scheduler, log
│   ├── Purchase/                    PurchaseService (Thanh toán)
│   ├── Validation/                  ValidationService, StoreReceiptValidator (Xác minh)
│   ├── Inventory/                   InventoryService, TransactionLedger (Vật phẩm)
│   ├── Entitlements/                EntitlementService (Quyền lợi)
│   ├── Store/                       IStoreProvider, StoreProviderRegistry, MockStoreProvider
│   ├── Components/                  IAPBuyButton, IAPRestoreButton, IAPEntitlementGate
│   └── RevenueCat/                  TNGame.IAP.RevenueCat.asmdef (only with TNGAME_IAP_REVENUECAT)
├── Editor/                          Settings menu, inspector, define sync, IAPIds generator
├── Tests/Editor/                    Edit Mode tests
└── Samples~/QuickStart/             ShopExample, VipExample, CustomServerValidator, EconomyBridge, CodeOnlySetup
```

---

## 15. License (Giấy phép)

MIT, see [LICENSE](LICENSE). RevenueCat is a trademark of its owner; this package is a community integration and is not affiliated with RevenueCat.
*(MIT, xem LICENSE. RevenueCat là thương hiệu của chủ sở hữu; package này là tích hợp cộng đồng, không liên kết với RevenueCat.)*
