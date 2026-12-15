# TNGame IAP

[![CI](https://github.com/thienkk25/TNGameIAP/actions/workflows/ci.yml/badge.svg)](https://github.com/thienkk25/TNGameIAP/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/thienkk25/TNGameIAP)](https://github.com/thienkk25/TNGameIAP/releases)

**Drop-in In-App Purchases for any Unity game, powered by RevenueCat.**
*(Gói In-App Purchase gắn vào là chạy cho mọi game Unity, chạy trên nền RevenueCat.)*

One config asset, one static API. You get Purchase, Validation, Inventory and Entitlements (VIP) on the App Store and Google Play without writing separate payment code for iOS and Android.
*(Một asset cấu hình, một API tĩnh. Bạn có sẵn Thanh toán, Xác minh, Kho đồ và Quyền lợi (VIP) cho App Store và Google Play, không phải viết code thanh toán riêng cho iOS và Android.)*

```csharp
GameIAP.Buy("gems_100", result =>
{
    if (result.IsSuccess) ShowToast("+100 gems!");   // rewards are already in the inventory (thưởng đã vào kho)
});

if (GameIAP.IsVip) EnableVipPerks();                  // owns a product ticked "Is Vip" (sở hữu gói được tick Is Vip)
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
10. [Testing (Kiểm thử)](#10-testing-kiểm-thử) — incl. [CI (Tích hợp liên tục)](#104-continuous-integration-tích-hợp-liên-tục)
11. [API reference (Tham chiếu API)](#11-api-reference-tham-chiếu-api)
12. [Using your own server (Dùng server riêng)](#12-using-your-own-server-dùng-server-riêng)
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
                                │  GameIAP.Buy / IsVip / GetItem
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
- **Three product types**: Consumable, Non-Consumable, Subscription, each with optional rewards: `Item`, `Unlock`, `Timed` or `Custom` (your code). *(Ba loại sản phẩm, mỗi loại có phần thưởng tuỳ chọn: cộng dồn, mở khoá, có thời hạn hoặc tuỳ chỉnh.)*
- **Exactly-once delivery**: a transaction ledger means a purchase is never granted twice, even after a crash. *(Trao đúng một lần: không bao giờ trao trùng, kể cả khi crash.)*
- **Recovery**: consumables that were paid but not delivered (crash, approved pending payment) are granted on the next sync. *(Trao lại giao dịch bị sót.)*
- **Offline VIP**: the last entitlement state is cached and expiry is checked locally. *(VIP offline: cache trạng thái và kiểm tra hết hạn tại máy.)*
- **Mock store in the Editor**: test success, cancel, failure, pending, network error and subscription expiry without a device. *(Store giả lập trong Editor để test mọi tình huống mà không cần thiết bị.)*
- **Own-server ready**: server validation with rich purchase data, server-authoritative rewards, async backend / cloud-save storage, server-granted entitlements, pending-delivery retry. *(Sẵn sàng cho server riêng: xác minh server với dữ liệu giao dịch đầy đủ, server trao thưởng, lưu trữ backend / cloud save bất đồng bộ, quyền lợi do server cấp, thử lại giao dịch chờ trao.)*
- **Pluggable**: custom validators, custom reward handler (your own wallet), custom storage, custom store provider. *(Mở rộng được: validator, handler thưởng, lưu trữ, store provider tuỳ chỉnh.)*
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

Pin a version with a tag: `https://github.com/thienkk25/TNGameIAP.git#v2.0.0`. *(Cố định phiên bản bằng tag.)*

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
| `vip_monthly` | Subscription, **Is Vip** ticked | `GameIAP.IsVip = true` while active *(VIP trong thời hạn gói)* |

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
4. **Entitlements** (optional) → only for products that use `Entitlement Id` in `IAPConfig`, e.g. `no_ads`: create it and attach the product. **VIP needs no entitlement**: tick `Is Vip` on the product. *(Tuỳ chọn, chỉ cho sản phẩm dùng `Entitlement Id`, ví dụ `no_ads`: tạo và gắn sản phẩm. **VIP không cần entitlement**, chỉ cần tick `Is Vip`.)*
5. **Offerings** (optional, for paywalls and A/B tests) → create a `default` offering with packages. *(Tuỳ chọn, cho paywall và A/B test.)*
6. **API keys** → copy the public `appl_` / `goog_` keys into `IAPConfig`, step by step in [6.1](#61-api-keys-setup-cấu-hình-khoá-api). *(Sao chép khoá public vào `IAPConfig`, chi tiết ở mục 6.1.)*

Mapping between RevenueCat and `IAPConfig` *(Liên hệ giữa RevenueCat và `IAPConfig`)*:

| RevenueCat | IAPConfig |
|---|---|
| Product identifier (store id) | `id` or `appleProductId` / `googleProductId` |
| Entitlement identifier | `entitlementId` (optional · tuỳ chọn) |
| (no equivalent / không có) | `isVip` (makes `GameIAP.IsVip` true · bật `GameIAP.IsVip`) |
| (no equivalent / không có) | `rewards` (items, unlocks, timed boosts, custom · vật phẩm, mở khoá, có thời hạn, tuỳ chỉnh) |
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
| RevenueCat **secret** key *(khoá **secret**)* | `sk_xxxxxxxx` | **Never in the game.** Only on your own server (REST API, see 12.2). *(**Không bao giờ để trong game.** Chỉ để trên server của bạn.)* |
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
| `enableSignatureVerification` | on | RevenueCat *Informational* entitlement verification. *(Bật xác minh chữ ký phản hồi.)* |
| `rejectFailedVerification` | on | Do not deliver when verification **failed**. *(Không trao khi xác minh thất bại.)* |
| `validationTimeoutSeconds` | 15 | Max wait for each custom validator. *(Thời gian chờ tối đa cho mỗi validator tuỳ chỉnh.)* |
| `recoverUnprocessedTransactions` | on | Grant consumables that were paid but not delivered. *(Trao lại vật phẩm đã trả tiền nhưng chưa trao.)* |
| `serverAuthoritative` | off | Rewards are granted by your server; a validator must return `GrantedOnServer` (12.3). *(Server của bạn trao thưởng.)* |
| `retryOnAppResume` | on | Retry pending deliveries when the app returns to the foreground (12.6). *(Thử trao lại khi app quay lại.)* |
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
| `platforms` | `All` (default), `AppleOnly` or `GoogleOnly`. On the other platform the product is not loaded and cannot be bought, see [8.5](#85-prices-giá). *(Nền tảng bán gói: tất cả, chỉ Apple, chỉ Google. Ở nền tảng còn lại gói không được tải và không mua được.)* |
| `appleProductId` / `googleProductId` | Optional per-store id. *(Id riêng cho từng store, tuỳ chọn.)* |
| `isVip` | Tick it and buying this product makes `GameIAP.IsVip` true: forever for Non-Consumable, while active for Subscription. Not for Consumable. *(Tick thì mua sản phẩm này `GameIAP.IsVip` = true: vĩnh viễn với Non-Consumable, trong thời hạn với Subscription.)* |
| `entitlementId` | Optional. RevenueCat entitlement unlocked by this product, e.g. `no_ads`, checked with `GameIAP.HasEntitlement`. Not needed for VIP. *(Tuỳ chọn. Quyền lợi RevenueCat mà sản phẩm mở khoá, kiểm tra bằng `HasEntitlement`. VIP không cần.)* |
| `rewards` | Optional. What the player gets per purchase: `Item`, `Unlock`, `Timed` or `Custom`, see [8.7](#87-inventory-and-rewards-kho-đồ-và-phần-thưởng). *(Tuỳ chọn. Người chơi nhận gì mỗi lần mua, xem 8.7.)* |
| `mockPrice` | Price label used by the Mock store. *(Giá hiển thị cho Mock store.)* |

At the top, the inspector has a **Store Mode switch: `Auto | Mock | RevenueCat`** (also in `Tools ▸ TNGame IAP ▸ Store Mode`), and shows **which store is used** in the Editor and in the next build (active build target, *Development Build* ticked or not), and warns when that build would fail: Mock in a release build, RevenueCat SDK missing, or the API key for that platform empty. Change `storeMode` and the box updates at once.
*(Đầu inspector có **nút chuyển Store Mode: `Auto | Mock | RevenueCat`** (cũng có ở menu `Tools ▸ TNGame IAP ▸ Store Mode`), và cho biết **store đang dùng** trong Editor và trong bản build kế tiếp (theo nền tảng đang chọn và ô Development Build), và cảnh báo khi bản build đó sẽ lỗi: Mock ở bản release, thiếu RevenueCat SDK, hoặc chưa nhập khoá API của nền tảng. Đổi `storeMode` là ô này cập nhật ngay.)*

```
Store Mode   [ Auto ][ Mock ][ RevenueCat ]
Store in use (Store đang dùng)
• Editor: Mock store, fake and free purchases.
• Android release build: RevenueCat, real purchases.
```

It also shows live problems (duplicate ids, secret keys, missing entitlement…) and a **Generate IAPIds.cs** button, which writes the product, item and entitlement ids as constants so a typo becomes a compile error:
*(Inspector cũng hiện lỗi cấu hình ngay lập tức, và có nút **Generate IAPIds.cs** sinh id sản phẩm, vật phẩm, quyền lợi thành hằng số để gõ sai là lỗi biên dịch:)*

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
            foreach (var r in result.GrantedRewards) Debug.Log("+" + r);   // "gem x100", "unlock skin_dragon", "xp_x2 +1d"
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
    GameIAP.VipChanged        += isVip => RefreshVipUI(isVip);   // VIP on / off (VIP bật / tắt)
    GameIAP.EntitlementsChanged += _ => RefreshPerks();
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

**Products on one platform only** *(Gói chỉ bán trên một nền tảng)*: set **Platforms** to `Apple Only` or `Google Only`. On the other platform the product is not loaded (no "Store did not return product" warning), `GetProduct` returns `null` and `Buy` fails with `ProductNotFound`. In the Editor this follows the active build target, so the Mock store hides it too. Products bought on the other platform still count after `GameIAP.LogIn` with the same account.
*(Đặt **Platforms** = `Apple Only` hoặc `Google Only`. Ở nền tảng còn lại gói không được tải (không còn cảnh báo "Store did not return product"), `GetProduct` trả về `null` và `Buy` báo `ProductNotFound`. Trong Editor theo build target đang chọn, nên Mock store cũng ẩn gói. Gói đã mua ở nền tảng kia vẫn được tính khi `GameIAP.LogIn` cùng một tài khoản.)*

```csharp
// Show the button only when this platform's store sells the product (Chỉ hiện nút khi store của nền tảng này bán gói)
iosPackButton.SetActive(GameIAP.GetProduct("ios_pack") != null);
```

### 8.6 VIP and entitlements (VIP và quyền lợi)

**VIP**: tick **Is Vip** on every product that gives VIP. Buying any of them makes `GameIAP.IsVip` true: forever for a Non-Consumable, while active for a Subscription. Nothing to set up in RevenueCat.
*(**VIP**: tick **Is Vip** cho mọi gói bán VIP. Mua gói nào trong số đó thì `GameIAP.IsVip` = true: vĩnh viễn với Non-Consumable, trong thời hạn với Subscription. Không cần cấu hình gì trên RevenueCat.)*

| Id | Type | Is Vip |
|---|---|---|
| `vip_monthly` | Subscription | ✓ |
| `vip_yearly` | Subscription | ✓ |
| `vip_lifetime` | NonConsumable | ✓ |

```csharp
if (GameIAP.IsVip) coinMultiplier = 2;

GameIAP.VipChanged += isVip => vipBadge.SetActive(isVip);    // bought, restored or expired (mua, khôi phục, hết hạn)

EntitlementStatus vip = GameIAP.GetEntitlement(GameIAP.VipEntitlementId);
if (vip != null && vip.IsActive)
{
    TimeSpan? left = vip.TimeRemaining(DateTime.UtcNow);      // null = lifetime (vĩnh viễn)
}
```

**Other entitlements** (optional): for things like "no ads", set `Entitlement Id` on the product (e.g. `no_ads`), create the same entitlement in RevenueCat and attach the product, then check it with `HasEntitlement`.
*(**Quyền lợi khác** (tuỳ chọn): ví dụ "gỡ quảng cáo", đặt `Entitlement Id` cho sản phẩm (ví dụ `no_ads`), tạo entitlement cùng tên trên RevenueCat và gắn sản phẩm, rồi kiểm tra bằng `HasEntitlement`.)*

```csharp
if (GameIAP.HasEntitlement("no_ads")) ads.HideBanner();

GameIAP.RefreshEntitlements();   // force a sync, e.g. when the shop opens (đồng bộ lại, ví dụ khi mở shop)
```

No code: add **IAP Entitlement Gate**, leave `Entitlement Id` empty for VIP (or set `no_ads`…), and fill `Show When Active` (VIP badge) / `Show When Inactive` (banner ad, "Go VIP" button).
*(Không cần code: thêm **IAP Entitlement Gate**, để trống `Entitlement Id` cho VIP (hoặc đặt `no_ads`…), rồi điền `Show When Active` (huy hiệu VIP) / `Show When Inactive` (banner, nút "Lên VIP").)*

### 8.7 Inventory and rewards (Kho đồ và phần thưởng)

Each product can give **any number of rewards** (none, one, or a bundle). Pick a **Type** per reward; the inspector only shows the fields that type needs, with a hint on how to check it in code.
*(Mỗi sản phẩm có thể có **bao nhiêu phần thưởng cũng được**: không có, một, hoặc cả gói. Chọn **Type** cho từng phần thưởng; inspector chỉ hiện các ô cần cho loại đó, kèm gợi ý cách kiểm tra trong code.)*

| Type | Fields (Ô) | What it does (Làm gì) | Check in code (Kiểm tra) |
|---|---|---|---|
| `Item` | Item Id, Amount | Adds Amount every purchase: gems, coins, lives. *(Cộng dồn mỗi lần mua.)* | `GameIAP.GetItem("gem")` |
| `Unlock` | Unlock Id | Unlocks forever, never stacks: skin, character, level pack. *(Mở khoá vĩnh viễn, không cộng dồn.)* | `GameIAP.HasItem("skin_dragon")` |
| `Timed` | Timed Id, Duration (d/h/m) | Active for a time, buying again adds time: 2x XP, season pass, no-ads 7 days. *(Có thời hạn, mua tiếp thì cộng thêm thời gian.)* | `GameIAP.HasTimed("xp_x2")`, `GetTimeLeft` |
| `Custom` | Reward Id, Data | Calls **your code** with any data: unlock a hero, open a popup, call your server. *(Gọi **code của bạn** kèm dữ liệu tuỳ ý.)* | `GameIAP.SetCustomRewardHandler` |

Example bundle `starter_pack` *(Ví dụ gói khởi đầu)*: `Item gem × 300` + `Unlock skin_dragon` + `Timed xp_x2 1d` + `Custom hero = hero_02`.

```csharp
// Custom rewards: register in Awake. Rewards delivered before a handler exists are kept (even across restarts)
// and handed over once it is set, so none is lost.
// (Đăng ký trong Awake. Phần thưởng đến trước khi có handler được giữ lại, kể cả khi tắt game, rồi giao sau, không bị mất.)
void Awake()
{
    GameIAP.SetCustomRewardHandler(reward =>
    {
        if (reward.ItemId == "hero") HeroManager.Unlock(reward.Data);   // Data = "hero_02"
    });
}

// Timed rewards (Phần thưởng có thời hạn)
if (GameIAP.HasTimed("xp_x2")) xp *= 2;
timerLabel.text = GameIAP.GetTimeLeft("xp_x2").ToString(@"hh\:mm\:ss");
GameIAP.AddTime("xp_x2", TimeSpan.FromHours(1));   // e.g. a quest reward (ví dụ thưởng nhiệm vụ)
```

Every reward is delivered **exactly once** per purchase, whatever its type. Full example: `Samples~/QuickStart/CustomRewardExample.cs`.
*(Mọi phần thưởng được trao **đúng một lần** cho mỗi giao dịch, dù là loại nào.)*

```csharp
long gems = GameIAP.GetItem("gem");
bool ok   = GameIAP.TrySpendItem("gem", 50);      // false if not enough (false nếu không đủ)
GameIAP.AddItem("gem", 10);                       // daily reward, quest… (thưởng hằng ngày, nhiệm vụ…)
bool noAds = GameIAP.OwnsProduct("remove_ads");   // non-consumable delivered (đã sở hữu sản phẩm vĩnh viễn)
```

Inventory is stored in `PlayerPrefs` by default. For a backend / cloud save, see [12.4](#124-backend--cloud-save-storage-lưu-trữ-lên-backend--cloud-save); for a server-owned wallet, see [12.3](#123-server-authoritative-economy-kinh-tế-do-server-quản-lý); to use your own local wallet, see [12.7](#127-use-your-own-economy-without-a-server-dùng-ví-riêng-không-cần-server).
*(Kho đồ mặc định lưu bằng `PlayerPrefs`. Lưu lên backend / cloud xem 12.4; ví do server quản lý xem 12.3; dùng ví local riêng xem 12.7.)*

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
    .AddConsumable("gems_100", Reward.Item("gem", 100))
    .AddConsumable("starter_pack",
        Reward.Item("gem", 500),
        Reward.Unlock("skin_dragon"),
        Reward.Timed("xp_x2", TimeSpan.FromHours(24)),
        Reward.Custom("hero", "hero_02"))
    .AddNonConsumable("remove_ads", "no_ads", new Reward("no_ads", 1))
    .AddVipSubscription("vip_monthly")       // Is Vip, while active (VIP trong thời hạn)
    .AddVipSubscription("vip_yearly")
    .AddVipLifetime("vip_lifetime")          // Is Vip, forever (VIP vĩnh viễn)
    .AddConsumable("ios_pack", Reward.Item("gem", 500))
    .SetPlatforms("ios_pack", ProductPlatforms.AppleOnly);   // App Store only (chỉ App Store)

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

The package ships Edit Mode tests covering buy, cancel, pending, ownership, subscription expiry, validation, recovery, restore, persistence, offline cache, offerings and the own-server features (server grants, async storage, server entitlements, retry). To run them, add the package to `testables` in `Packages/manifest.json` and open `Window ▸ General ▸ Test Runner`.
*(Package có sẵn test Edit Mode, gồm cả các tính năng server riêng. Để chạy, thêm package vào `testables` rồi mở Test Runner.)*

```json
"testables": ["com.tngame.iap"]
```

### 10.4 Continuous integration (Tích hợp liên tục)

The repository ships two GitHub Actions workflows in `.github/workflows/`. *(Repo có sẵn hai workflow GitHub Actions.)*

| Workflow | Runs on (Chạy khi) | What it does (Làm gì) |
|---|---|---|
| `ci.yml` | push to `main`, pull requests, manual | **Package checks** (always): `package.json` fields and version, matching `CHANGELOG` entry, valid `.asmdef` JSON, every asset has a `.meta`, no orphan `.meta`, no duplicate GUIDs. **Unity tests** (when a license secret is set): builds a throw-away project in `.ci/TestProject`, imports the samples and runs the Edit Mode tests on Unity 2022.3 and 6000.0, with and without the RevenueCat SDK. *(Kiểm tra package luôn chạy; test Unity chạy khi có secret license, trên 2022.3 và 6000.0, có và không có SDK RevenueCat.)* |
| `release.yml` | push of a tag `v*`, manual | Fails if the tag differs from `package.json` or `CHANGELOG` has no entry, then creates the GitHub Release with the `CHANGELOG` section and the install URL as notes. An existing release is left unchanged unless you run it by hand. *(Báo lỗi nếu tag lệch `package.json` hoặc thiếu mục CHANGELOG, rồi tạo GitHub Release từ CHANGELOG. Release đã có chỉ bị ghi đè khi chạy tay.)* |

**Enable the Unity tests (Bật test Unity)**: without these secrets the Unity job is skipped with a warning and only the package checks run. Add them in *Settings ▸ Secrets and variables ▸ Actions*: *(Không có secret thì job Unity bị bỏ qua, chỉ chạy kiểm tra package.)*

| Secret | Value (Giá trị) |
|---|---|
| `UNITY_EMAIL` | Unity account email. *(Email tài khoản Unity.)* |
| `UNITY_PASSWORD` | Unity account password. *(Mật khẩu tài khoản Unity.)* |
| `UNITY_LICENSE` | **Personal license**: full contents of `Unity_lic.ulf`, created when you activate a license in Unity Hub (macOS `/Library/Application Support/Unity/`, Windows `C:\ProgramData\Unity\`). *(Bản Personal: toàn bộ nội dung file `Unity_lic.ulf` sau khi kích hoạt license trong Unity Hub.)* |
| `UNITY_SERIAL` | **Pro / Plus license** only, instead of `UNITY_LICENSE`. *(Chỉ cho bản Pro / Plus, dùng thay `UNITY_LICENSE`.)* |

See the [GameCI activation guide](https://game.ci/docs/github/activation) for details. Pull requests from forks never receive secrets, so they only run the package checks. *(Xem hướng dẫn kích hoạt của GameCI. PR từ fork không nhận secret nên chỉ chạy kiểm tra package.)*

**Release steps (Các bước phát hành)**:

1. Bump `version` in `package.json` and add a `## [X.Y.Z] - date` section to `CHANGELOG.md`. *(Tăng version và thêm mục CHANGELOG.)*
2. Commit and push to `main`, wait for CI to pass. *(Commit, push và chờ CI xanh.)*
3. Tag and push: *(Tạo tag và push:)*

```bash
git tag vX.Y.Z && git push origin vX.Y.Z
```

To create the release for a tag that already exists (for example `v1.1.0`), open *Actions ▸ Release ▸ Run workflow* and enter the tag. *(Để tạo release cho tag đã có, vào Actions ▸ Release ▸ Run workflow và nhập tag.)*

Run the package checks locally before pushing: *(Chạy kiểm tra package ở máy trước khi push:)*

```bash
python3 .github/scripts/check_package.py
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
| `HasEntitlement(id)`, `GetEntitlement(id)`, `RefreshEntitlements(cb)` | Entitlements. *(Quyền lợi.)* |
| `GetItem`, `HasItem`, `AddItem`, `TrySpendItem`, `OwnsProduct` | Inventory. *(Kho đồ.)* |
| `AddValidator`, `RemoveValidator` | Extra validation, callable before init. *(Xác minh bổ sung, gọi được trước khi khởi tạo.)* |
| `SetRewardHandler(IRewardHandler)` | Route Item / Unlock / Timed rewards to your economy, callable before init. *(Chuyển thưởng sang kinh tế riêng.)* |
| `SetCustomRewardHandler(Action<RewardGrant>)` | Receive Custom rewards; queued until set. *(Nhận phần thưởng Custom; được giữ lại tới khi đặt handler.)* |
| `HasTimed(id)`, `GetTimeLeft(id)`, `AddTime(id, duration)` | Timed rewards. *(Phần thưởng có thời hạn.)* |
| `AddEntitlementProvider`, `RemoveEntitlementProvider` | Entitlements from your server. *(Quyền lợi từ server.)* |
| `CustomStorage` | Storage used when GameIAP creates its manager. *(Lưu trữ tuỳ chỉnh.)* |
| `PendingDeliveries`, `RetryPendingDeliveries(cb)` | Paid but not delivered purchases. *(Giao dịch đã trả tiền nhưng chưa trao.)* |
| `LogIn(userId, cb)`, `LogOut(cb)` | Identity. *(Định danh.)* |
| Events: `Initialized`, `InitializeFailed`, `PurchaseCompleted`, `InventoryChanged`, `EntitlementsChanged`, `ProductsUpdated` | Global events (kept across re-init). *(Sự kiện toàn cục.)* |

### Services (Dịch vụ) — `GameIAP.Purchase / Validation / Inventory / Entitlements`

| Service | Members |
|---|---|
| `PurchaseService` | `Buy`, `BuyPackage`, `Restore`, `IsPurchasing`, `GetPendingDeliveries`, `RetryPendingDeliveries`, events `PurchaseStarted`, `PurchaseCompleted` |
| `ValidationService` | `AddValidator`, `RemoveValidator`, `ClearValidators`, `UseBuiltInValidator` |
| `InventoryService` | `Get`, `Has`, `Add`, `TrySpend`, `Set`, `All`, `OwnsProduct`, `HasTimed`, `GetTimeLeft`, `GetExpiration`, `AddTime`, `CustomRewardHandler`, `PendingCustomRewards`, `ApplyServerBalances`, `RewardHandler`, `ResetLocalData`, events `ItemChanged`, `RewardGranted` |
| `EntitlementService` | `IsActive`, `Get`, `GetFromSource`, `All`, `Active`, `SetExternal`, `ClearExternal`, `ExternalSources`, `LastSyncUtc`, `IsFromCache`, `CheckExpirations`, `ClearCache`, events `Changed`, `EntitlementChanged` |

### Main types (Kiểu dữ liệu chính)

`PurchaseResult` (`Status`, `Source`, `Product`, `ProductId`, `StoreProductId`, `TransactionId`, `GrantedRewards`, `GrantedByServer`, `Error`, `IsSuccess`, `IsCancelled`) · `ValidationRequest` / `ValidationResult` (`Valid`, `Invalid`, `GrantedOnServer`) · `PendingDelivery` · `IAsyncIAPStorage` / `AsyncStorageAdapter` · `IEntitlementProvider` · `RestoreResult` · `ProductInfo` · `EntitlementStatus` · `OfferingInfo` / `PackageInfo` · `IAPError` (`Code`, `Message`, `NativeCode`, `NativeMessage`) · `CustomerSnapshot`.

---

## 12. Using your own server (Dùng server riêng)

Everything works without a backend. If you have one, TNGame IAP plugs into it at five points. All of them are optional and can be combined.
*(Mọi thứ chạy được mà không cần backend. Nếu bạn có server, TNGame IAP gắn vào ở năm điểm. Tất cả đều tuỳ chọn và kết hợp được.)*

| # | Need (Nhu cầu) | API |
|---|---|---|
| 12.2 | Server checks every purchase before delivery *(Server kiểm tra mọi giao dịch trước khi trao)* | `IPurchaseValidator`, `GameIAP.AddValidator` |
| 12.3 | Server grants the rewards (server-authoritative economy) *(Server trao thưởng, kinh tế do server quản lý)* | `ValidationResult.GrantedOnServer`, `serverAuthoritative`, `Inventory.ApplyServerBalances` |
| 12.4 | Save inventory / ledger to your backend or cloud save *(Lưu kho đồ / sổ giao dịch lên backend hoặc cloud save)* | `IAsyncIAPStorage`, `AsyncStorageAdapter`, `GameIAP.CustomStorage` |
| 12.5 | Server grants VIP / entitlements outside the store *(Server cấp VIP / quyền lợi ngoài store)* | `IEntitlementProvider`, `Entitlements.SetExternal` |
| 12.6 | Retry purchases the server could not process *(Thử lại giao dịch server chưa xử lý được)* | `GameIAP.PendingDeliveries`, `GameIAP.RetryPendingDeliveries`, `retryOnAppResume` |

### 12.1 Register in `Awake` (Đăng ký trong `Awake`)

GameIAP initializes automatically right after the first scene's `Awake`, and purchases that were paid but not delivered are processed **during** initialization. Register your validators, reward handler, entitlement providers and storage in `Awake`, so these startup purchases go through them too.
*(GameIAP tự khởi tạo ngay sau `Awake` của scene đầu tiên, và các giao dịch đã trả tiền nhưng chưa trao được xử lý **trong lúc** khởi tạo. Hãy đăng ký validator, reward handler, entitlement provider và storage trong `Awake`, để các giao dịch lúc khởi động cũng đi qua chúng.)*

```csharp
public class ServerSetup : MonoBehaviour
{
    void Awake()   // not Start, not WhenReady (không dùng Start hay WhenReady)
    {
        GameIAP.CustomStorage = new AsyncStorageAdapter(new MyCloudSave());                       // 12.4
        GameIAP.AddValidator(new CustomServerValidator(ApiUrl + "/iap/verify", () => Auth.Token));  // 12.2 / 12.3
        GameIAP.AddEntitlementProvider(new ServerEntitlementProvider(ApiUrl + "/entitlements", () => Auth.Token)); // 12.5
        GameIAP.SetRewardHandler(new MyEconomy());                                                  // 12.7
    }
}
```

If the player must sign in to your backend first, turn off `Auto Initialize` and call `GameIAP.Initialize(config, ok => {}, appUserId: myUserId)` after login. Then the RevenueCat user id equals your user id, which makes server checks simple.
*(Nếu người chơi phải đăng nhập backend trước, tắt `Auto Initialize` rồi gọi `GameIAP.Initialize(..., appUserId: myUserId)` sau khi đăng nhập. Khi đó id người dùng RevenueCat trùng id của bạn, server kiểm tra dễ hơn.)*

### 12.2 Server-side validation (Xác minh phía server)

RevenueCat already validates every receipt with Apple/Google. Your server can add its own check: it calls the RevenueCat REST API with the **secret** key (`GET /v1/subscribers/{app_user_id}`) and confirms that the transaction belongs to that player. A complete client is in `Samples~/QuickStart/CustomServerValidator.cs` (auth header, idempotency header, timeout).
*(RevenueCat đã xác minh mọi hoá đơn với Apple/Google. Server của bạn có thể kiểm tra thêm: gọi RevenueCat REST API bằng khoá **secret** và xác nhận giao dịch thuộc người chơi đó. Client đầy đủ trong sample, có header xác thực, header idempotency và timeout.)*

```csharp
public class MyValidator : IPurchaseValidator
{
    public string Name => "MyServer";

    public void Validate(ValidationRequest req, Action<ValidationResult> done)
    {
        MyApi.Verify(req.AppUserId, req.TransactionId, req.Product.id,
            ok    => done(ok ? ValidationResult.Valid() : ValidationResult.Invalid("rejected")),
            error => done(ValidationResult.Invalid("server down: " + error)));   // retried later (thử lại sau)
    }
}
```

**Data sent to your server** — `ValidationRequest` *(Dữ liệu gửi cho server)*:

| Property | Description (Mô tả) |
|---|---|
| `TransactionId` | Store transaction id. **Use it as the idempotency key.** *(Dùng làm khoá idempotency.)* |
| `AppUserId` | RevenueCat user id (your id after `LogIn`). *(Id người dùng RevenueCat.)* |
| `Product`, `StoreProductId` | Game product and store product id. *(Sản phẩm game và id store.)* |
| `Source` | `Purchase`, `Restore` or `Recovered` (retry). *(Nguồn: mua, khôi phục, trao lại.)* |
| `PurchaseDateUtc` | Purchase time from the store. *(Thời điểm mua.)* |
| `Price`, `CurrencyCode`, `PriceString` | Localized price (for analytics / fraud rules). *(Giá đã bản địa hoá, cho thống kê / chống gian lận.)* |
| `Platform` | `ios`, `android`, `amazon`, `editor`… |
| `StoreName` | `RevenueCat`, `Mock` or your provider. *(Tên store provider.)* |
| `OriginalJson`, `Signature` | Google Play only: raw purchase JSON (with purchase token) and signature, for direct Google API checks. *(Chỉ Google Play: JSON gốc có purchase token và chữ ký.)* |
| `Customer` | Full `CustomerSnapshot` returned by RevenueCat. *(CustomerInfo đầy đủ.)* |

**Rules for validators** *(Quy tắc cho validator)*

- Call `done` exactly once, on the main thread (`UnityWebRequest` callbacks already are). *(Gọi `done` đúng một lần, trên main thread.)*
- Validators run in order after the built-in check, each with `validationTimeoutSeconds` (default 15 s). *(Chạy theo thứ tự sau kiểm tra có sẵn, mỗi cái có timeout.)*
- `Invalid` or a timeout means **nothing is delivered now**. The transaction stays pending and is retried (12.6), so a server outage never loses a purchase. *(`Invalid` hoặc timeout thì **chưa trao**; giao dịch được thử lại nên server lỗi cũng không mất giao dịch.)*
- **Your endpoint must be idempotent per `TransactionId`.** A retry (after a timeout, crash or lost response) must answer "valid" again **without** granting a second time. *(**Endpoint phải idempotent theo `TransactionId`.** Lần thử lại phải trả "valid" mà **không** trao lần hai.)*

Server pseudo-code *(Mã giả phía server)*:

```js
// POST /iap/verify   (Authorization: Bearer <player token>, Idempotency-Key: <transactionId>)
const player = auth(req);                                       // who is calling (ai đang gọi)
const done = await db.findGrant(req.body.transactionId);
if (done) return res.json({ valid: true, grantedByServer: true, balances: await wallet(player) });   // idempotent

const rc = await fetch(`https://api.revenuecat.com/v1/subscribers/${encodeURIComponent(player.id)}`,
  { headers: { Authorization: `Bearer ${RC_SECRET_KEY}` } }).then(r => r.json());
const tx = Object.values(rc.subscriber.non_subscriptions).flat()
  .find(t => t.store_transaction_id === req.body.transactionId);
if (!tx) return res.json({ valid: false, reason: "unknown transaction" });

await db.grantOnce(req.body.transactionId, player, rewardsFor(req.body.productId)); // unique index on transactionId
res.json({ valid: true, grantedByServer: true,
           rewards: rewardsFor(req.body.productId), balances: await wallet(player) });
```

> For subscriptions, check `rc.subscriber.entitlements` / `subscriptions` instead of `non_subscriptions`. *(Với gói đăng ký, kiểm tra `entitlements` / `subscriptions`.)*

### 12.3 Server-authoritative economy (Kinh tế do server quản lý)

When the server owns the wallet, the client must not add rewards itself. *(Khi server giữ ví, client không được tự cộng thưởng.)*

1. Tick **`Server Authoritative`** in the config (or `IAPConfig.WithServerAuthoritative()`). *(Tick `Server Authoritative` trong config.)*
2. In your validator, after the server has granted, return: *(Trong validator, sau khi server đã trao, trả về:)*

```csharp
done(ValidationResult.GrantedOnServer(
    rewards:  new[] { new Reward("gem", 100) },                    // what was granted, for UI (đã trao gì, để hiện UI)
    balances: new Dictionary<string, long> { { "gem", 1300 } }));  // new authoritative balances (số dư chuẩn mới)
```

What happens then *(Điều xảy ra sau đó)*:

- The local inventory **does not add** rewards. It only copies `balances`, so `GameIAP.GetItem("gem")` shows the server value. *(Kho local **không cộng** thưởng, chỉ chép `balances`.)*
- `PurchaseResult.GrantedByServer` is `true` and `GrantedRewards` lists the server rewards. *(Kết quả có `GrantedByServer = true`.)*
- `IRewardHandler` is **not** called. Listen to `GameIAP.PurchaseCompleted` / `Inventory.RewardGranted` (with `GrantedByServer = true`) to refresh UI. *(Handler **không** được gọi; nghe sự kiện để cập nhật UI.)*
- The ledger still records the transaction, so it is never sent again. *(Sổ giao dịch vẫn ghi nhận nên không gửi lại.)*
- With `Server Authoritative` on, if no validator returns `GrantedOnServer`, the purchase becomes `ValidationFailed` and nothing is granted locally. This protects you from a misconfigured build. *(Bật `Server Authoritative` mà không validator nào trả `GrantedOnServer` thì giao dịch thành `ValidationFailed`, không trao gì local.)*

Sync balances at other times, e.g. after login: *(Đồng bộ số dư lúc khác, ví dụ sau đăng nhập:)*

```csharp
GameIAP.Inventory.ApplyServerBalances(new Dictionary<string, long> { { "gem", 1300 }, { "coin", 50 } });
```

### 12.4 Backend / cloud save storage (Lưu trữ lên backend / cloud save)

Implement `IAsyncIAPStorage` for any async backend (REST, Firebase, PlayFab, Unity Cloud Save…) and wrap it in `AsyncStorageAdapter`. Full example: `Samples~/QuickStart/CloudStorageExample.cs`.
*(Cài `IAsyncIAPStorage` cho backend bất đồng bộ bất kỳ rồi bọc bằng `AsyncStorageAdapter`.)*

```csharp
public class MyCloudSave : IAsyncIAPStorage
{
    public void Load(IReadOnlyList<string> keys, Action<IReadOnlyDictionary<string, string>, Exception> done)
        => MyBackend.Get(keys, values => done(values, null), error => done(null, error));

    public void Save(IReadOnlyDictionary<string, string> changes, Action<Exception> done)   // null value = delete (null = xoá)
        => MyBackend.Set(changes, () => done(null), error => done(error));
}

void Awake() => GameIAP.CustomStorage = new AsyncStorageAdapter(new MyCloudSave());
```

How the adapter behaves *(Cách adapter hoạt động)*:

- **Offline first**: reads and writes go to a local cache (PlayerPrefs) immediately; the game never waits for the network. *(Đọc/ghi vào cache local ngay, game không phải chờ mạng.)*
- **Preload**: at initialization the remote data is loaded and merged before inventory/entitlements are read. If the backend is unreachable, the local cache is used. *(Khi khởi tạo, dữ liệu từ xa được tải và gộp trước; mất mạng thì dùng cache local.)*
- **Merge rules**: the delivery ledger is a **union** (a purchase delivered on any device is never delivered again); entitlements keep the newest sync; other keys take the remote value unless the local change was never uploaded. Override with `adapter.Resolver = (key, local, remote) => ...`. *(Sổ giao dịch lấy **hợp**; quyền lợi lấy bản mới nhất; key khác lấy từ xa trừ khi thay đổi local chưa được đẩy lên. Ghi đè bằng `Resolver`.)*
- **Push & retry**: every save pushes changed keys; failures are kept (even across restarts) and pushed again on the next save or `adapter.Flush()`. `PushFailed` tells you about errors. *(Mỗi lần lưu đẩy key thay đổi; lỗi được giữ lại, kể cả qua lần khởi động sau, và đẩy lại sau.)*
- Callbacks may come from any thread; the adapter moves them to the main thread. *(Callback từ thread nào cũng được; adapter chuyển về main thread.)*

Synced keys: `tngame.iap.inventory`, `tngame.iap.ledger`, `tngame.iap.entitlements`. *(Các key được đồng bộ.)*

A plain synchronous `IIAPStorage` still works too: `GameIAP.CustomStorage = new MyStorage();`. *(Vẫn dùng được `IIAPStorage` đồng bộ.)*

### 12.5 Entitlements from your server (Quyền lợi từ server)

VIP from an event, a pre-registration gift, support compensation… Implement `IEntitlementProvider`. The result is merged with RevenueCat: `GameIAP.IsVip` / `HasEntitlement` are true if **any** source is active (return `GameIAP.VipEntitlementId` to give VIP), and `GetEntitlement` returns the best status (active, latest expiry, lifetime first). Full example: `Samples~/QuickStart/ServerEntitlementProvider.cs`.
*(VIP từ event, quà đăng ký trước, đền bù… Cài `IEntitlementProvider`. Kết quả gộp với RevenueCat: `IsVip` / `HasEntitlement` đúng (trả về `GameIAP.VipEntitlementId` để tặng VIP) nếu **bất kỳ** nguồn nào đang hoạt động; `GetEntitlement` trả trạng thái tốt nhất.)*

```csharp
public class MyEntitlements : IEntitlementProvider
{
    public string Name => "MyServer";

    public void Fetch(string appUserId, Action<IReadOnlyList<EntitlementStatus>, IAPError> done)
    {
        MyApi.GetEntitlements(appUserId, list => done(new[]
        {
            // GameIAP.VipEntitlementId turns GameIAP.IsVip on (bật GameIAP.IsVip)
            new EntitlementStatus(GameIAP.VipEntitlementId, isActive: true, productId: null, expirationUtc: list.VipUntilUtc, store: "SERVER"),
        }, null),
        error => done(null, new IAPError(IAPErrorCode.NetworkError, error)));   // keeps the cached values (giữ cache)
    }
}

void Awake() => GameIAP.AddEntitlementProvider(new MyEntitlements());
```

- Fetched on initialization, on `GameIAP.RefreshEntitlements()`, after `LogIn` / `LogOut`, or with `GameIAP.Manager.RefreshExternalEntitlements(cb)`. *(Được tải khi khởi tạo, khi làm mới, sau đăng nhập/đăng xuất.)*
- Cached for offline play, with local expiry checks. An error keeps the previous values. *(Được cache để chơi offline; lỗi thì giữ giá trị cũ.)*
- Already have the data, e.g. in your login response? Push it directly: *(Đã có dữ liệu sẵn, ví dụ trong phản hồi đăng nhập? Đẩy thẳng vào:)*

```csharp
GameIAP.Entitlements.SetExternal("login", new[] { new EntitlementStatus(GameIAP.VipEntitlementId, true, null, vipUntilUtc) });
GameIAP.Entitlements.ClearExternal("login");
```

> Alternative: grant a **promotional entitlement** through the RevenueCat REST API; it then arrives through RevenueCat like any purchase.
> *(Cách khác: cấp **promotional entitlement** qua RevenueCat REST API; nó sẽ về qua RevenueCat như giao dịch bình thường.)*

### 12.6 Pending deliveries and retry (Giao dịch chờ trao và thử lại)

A paid purchase stays **pending** while it cannot be delivered (server down, validator timeout, crash). *(Giao dịch đã trả tiền ở trạng thái **chờ** khi chưa trao được.)*

```csharp
// Show "1 purchase is being processed…" (Hiện "Có 1 giao dịch đang xử lý…")
int waiting = GameIAP.PendingDeliveries.Count;

// Retry now, e.g. from a "Retry" button or when your server reconnects (Thử lại ngay)
GameIAP.RetryPendingDeliveries(results =>
{
    foreach (var r in results) Debug.Log(r);   // Source = Recovered
});
```

Pending purchases are also retried automatically: *(Giao dịch chờ cũng được tự thử lại:)*

- on initialization and on every RevenueCat customer update; *(khi khởi tạo và mỗi lần RevenueCat cập nhật;)*
- on `GameIAP.RefreshEntitlements()`;
- when the app returns to the foreground (`retryOnAppResume`, at most every 30 s, only if something is pending). *(khi app quay lại foreground, tối đa 30 giây một lần, chỉ khi có giao dịch chờ.)*

### 12.7 Use your own economy without a server (Dùng ví riêng, không cần server)

If your game already has a local wallet / save system, route rewards there. The built-in balances are then left untouched, but the exactly-once ledger still applies.
*(Nếu game đã có ví / hệ thống save local, chuyển thưởng vào đó. Kho có sẵn không bị đụng tới, nhưng sổ trao đúng một lần vẫn hoạt động.)*

```csharp
public class MyEconomy : IRewardHandler
{
    // Item, Unlock and Timed rewards; Custom rewards go to SetCustomRewardHandler. (Custom đi tới SetCustomRewardHandler.)
    public void Grant(RewardGrant g)
    {
        switch (g.Type)                                    // your code (code của bạn)
        {
            case RewardType.Item:   Wallet.Add(g.ItemId, g.Amount); break;
            case RewardType.Unlock: Wallet.Unlock(g.ItemId); break;
            case RewardType.Timed:  Boosts.Extend(g.ItemId, g.Duration); break;
        }
        SaveSystem.Save();
    }
}

void Awake() => GameIAP.SetRewardHandler(new MyEconomy());
```

### 12.8 Custom store provider (Store provider tuỳ chỉnh)

Implement `IStoreProvider` (e.g. for a web/PC store) and register it, or pass it to `new IAPManager(config, myProvider)`.
*(Cài đặt `IStoreProvider`, ví dụ cho store web/PC, rồi đăng ký hoặc truyền vào `IAPManager`.)*

```csharp
StoreProviderRegistry.Register("Steam", () => new MySteamProvider());
GameIAP.Initialize(new IAPManager(config, StoreProviderRegistry.Create("Steam"), GameIAP.CustomStorage));
```

### 12.9 Existing RevenueCat `Purchases` object (Đã có object `Purchases` sẵn)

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
| VIP not active after buying | Tick `Is Vip` on that product (Non-Consumable or Subscription, not Consumable). *(Tick `Is Vip` cho gói đó, loại Non-Consumable hoặc Subscription.)* |
| Entitlement (e.g. `no_ads`) not active after buying | `entitlementId` must match the RevenueCat entitlement **and** the product must be attached to it in the dashboard. *(Id quyền lợi phải trùng **và** sản phẩm phải được gắn vào quyền lợi đó.)* |
| Compile errors after removing RevenueCat | The define is removed automatically; if not, delete `TNGAME_IAP_REVENUECAT` from Player Settings ▸ Scripting Define Symbols. *(Define tự gỡ; nếu không, xoá tay.)* |
| Mock purchases in a release build | Blocked on purpose. Set `storeMode` to `Auto` or `RevenueCat`. *(Cố ý chặn. Đặt `storeMode` về Auto hoặc RevenueCat.)* |
| Domain reload disabled | Supported: statics reset on `SubsystemRegistration`. *(Được hỗ trợ.)* |
| Purchase recovered at startup skipped my validator / handler | Register in `Awake`, not `Start` or `WhenReady` (12.1). *(Đăng ký trong `Awake`.)* |
| Server granted twice after a retry | Make your endpoint idempotent per `TransactionId` (12.2). *(Endpoint phải idempotent theo `TransactionId`.)* |

**Is it safe against cheating?** *(Có chống gian lận không?)* RevenueCat validates receipts server-side and the package can reject responses whose signature verification failed. The local inventory lives on the device, though, so for competitive or high-value economies add server validation (12.2) or let your server grant the rewards (12.3).
*(RevenueCat xác minh hoá đơn trên server, package từ chối phản hồi có chữ ký sai. Tuy nhiên kho đồ local nằm trên máy, nên với kinh tế giá trị cao hãy thêm xác minh server (12.2) hoặc để server trao thưởng (12.3).)*

**Do I need to call `Initialize`?** *(Có cần gọi `Initialize` không?)* No, as long as `autoInitialize` is on. Use `GameIAP.WhenReady` to wait for it. *(Không, nếu bật `autoInitialize`; dùng `WhenReady` để chờ.)*

---

## 14. Package layout (Cấu trúc package)

```
com.tngame.iap
├── package.json
├── Runtime/                         TNGame.IAP.asmdef (no dependencies · không phụ thuộc)
│   ├── GameIAP.cs                   static facade (facade tĩnh)
│   ├── Core/                        IAPManager, IAPConfig, ProductDefinition, models, storage, AsyncStorageAdapter, scheduler, log
│   ├── Purchase/                    PurchaseService (Thanh toán)
│   ├── Validation/                  ValidationService, StoreReceiptValidator (Xác minh)
│   ├── Inventory/                   InventoryService, TransactionLedger (Vật phẩm)
│   ├── Entitlements/                EntitlementService, IEntitlementProvider (Quyền lợi)
│   ├── Store/                       IStoreProvider, StoreProviderRegistry, MockStoreProvider
│   ├── Components/                  IAPBuyButton, IAPRestoreButton, IAPEntitlementGate
│   └── RevenueCat/                  TNGame.IAP.RevenueCat.asmdef (only with TNGAME_IAP_REVENUECAT)
├── Editor/                          Settings menu, inspector, define sync, IAPIds generator
├── Tests/Editor/                    Edit Mode tests
├── .github/                         CI and release workflows + scripts (hidden from Unity · Unity bỏ qua)
└── Samples~/QuickStart/             ShopExample, VipExample, CodeOnlySetup, EconomyBridge,
                                     CustomServerValidator, ServerEntitlementProvider, CloudStorageExample
```

---

## 15. License (Giấy phép)

MIT, see [LICENSE](LICENSE). RevenueCat is a trademark of its owner; this package is a community integration and is not affiliated with RevenueCat.
*(MIT, xem LICENSE. RevenueCat là thương hiệu của chủ sở hữu; package này là tích hợp cộng đồng, không liên kết với RevenueCat.)*
