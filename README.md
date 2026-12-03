# Hostpanel BTCPay Server plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an
invoice on the checkout of the merchant's own [BTCPay Server](https://btcpayserver.org), in Bitcoin or any other coin the store
accepts; the plugin reports the payment to the host. It uses the Greenfield API of BTCPay Server. It is an external plugin: a
separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `btcpay`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## BTCPay Server is self-hosted

There is no vendor host to call: every merchant runs their own BTCPay Server, so the server address is a setting. The plugin
calls only that address. See "The server address" below for what it accepts and why.

## What it does

| Host operation | BTCPay Greenfield API | Notes |
|---|---|---|
| Start a payment | `GET /api/v1/stores/{storeId}/invoices?orderId=` then `POST /api/v1/stores/{storeId}/invoices` | The store is asked first for the invoices of the order number. An invoice that is still `New` with no additional status, in the configured currency and priced exactly as the payment, is handed to the payer again, so a retry after a timeout leaves no orphan invoice; anything else creates a new one. One invoice for the exact fiat amount of the host invoice, in the configured currency, with the order number, the description and the payer's e-mail address (when the host knows one) as metadata, the host's return address as the redirect, the payer's language (two letters) as the checkout language and the optional checkout settings below. The payer is sent to `checkoutLink`, which must be `https`, carry no credentials, be on the configured server and name the invoice just created, or the payment is refused with an error saying the checkout link does not open the invoice. |
| Read the status | `GET /api/v1/stores/{storeId}/invoices/{invoiceId}` | See "Settlement". A truly unknown invoice (404 with the `invoice-not-found` code) is declined; every other failure is raised so the host asks again. |
| Webhook | `POST` to the callback route `/webhook` of the plugin, from your BTCPay Server | Optional, see "Webhook". It only asks the host to read the invoice sooner. Needs a host that offers `IPluginHostPaymentApi`. |
| Refund | `POST /api/v1/stores/{storeId}/invoices/{invoiceId}/refund` and the pull payment reads | A pull payment the payer claims; pending until paid out, see "Refunds". Needs a host with SDK 3.19.0. |
| Test Connection | `GET /api/v1/api-keys/current`, `GET /api/v1/stores/{storeId}/payment-methods?onlyEnabled=true` | See "Test Connection". |

Amounts: the invoice carries the fiat price as BTCPay's decimal text (`10.50` for 10.50 US dollars, `1500` for 1500 yen). The
conversion between the host's integer minor units and that text is exact in both directions: no rounding, no floating point and no
overflow. Text that would need rounding, carries a sign or an exponent, or does not fit a 64 bit integer is never read as an amount.

Payer details: when the host passes them, the e-mail address, the name, the phone number and the country of the payer are sent in
the invoice metadata (`buyerEmail`, `buyerName`, `buyerPhone`, `buyerCountry`), where BTCPay shows them in the invoice details. Each
is cleaned first and left out when it cannot be used: a name has its control characters removed and is cut to 100 characters; a
phone number is kept only as a plain number (an optional leading plus sign, digits, spaces and hyphens, at most 32 characters); a
country is kept only as two ASCII letters and written in upper case. None of them is ever logged. The name, phone number and
country need a host that fills the new `PaymentInstruction` members of SDK 3.11.0; an older host sends none of them.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `server_url` | url | yes | The address of your own BTCPay Server, for example `https://pay.example.com`, or `https://example.com/btcpay` when the server runs below a path. |
| `store_id` | text | yes | The id of the BTCPay store that receives the payments. Letters, digits, hyphens and underscores only. |
| `api_key` | secret | yes | A Greenfield API key. Stored encrypted by the host and never logged. It needs the permissions to create invoices and to view invoices of that store. Only visible ASCII characters are accepted, so a pasted space or line break never reaches a header. |
| `currency` | select (26 currencies) | yes | The one fiat currency invoices are priced in. The host offers BTCPay Server only for invoices in this currency. Defaults to `USD`. |
| `payment_tolerance` | number 0 to 100 | no | The percentage of the price that may be missing for an invoice to still count as paid (`checkout.paymentTolerance`), so a small shortfall caused by network fees does not end as a partial payment that is declined. Empty uses the store setting. |
| `expiration_minutes` | number | no | Minutes an unpaid invoice stays open (`checkout.expirationMinutes`). Whole number from 1 to 525600. Empty uses the store setting. |
| `monitoring_minutes` | number | no | Minutes an expired invoice is watched for a late payment (`checkout.monitoringMinutes`). Whole number from 1 to 525600. Empty uses the store setting. |
| `speed_policy` | text | no | Confirmations to wait for (`checkout.speedPolicy`): `MediumSpeed` (1), `LowMediumSpeed` (2) or `LowSpeed` (6), in any case. Anything else is refused. Empty uses the store setting. |
| `default_payment_method` | text | no | The payment method the checkout page opens with (`checkout.defaultPaymentMethod`), for example `BTC-CHAIN`. Empty uses the store setting. |
| `webhook_secret` | secret | no | The secret of the store webhook that BTCPay Server signs its notifications with. Stored encrypted by the host and never logged. Empty turns the webhook off: every call to the route is refused and payments are recorded by the host's regular check only. See "Webhook". |
| `payment_methods` | text | no | The payment methods the payer may choose from (`checkout.paymentMethods`), separated by commas, at most 20, for example `BTC-CHAIN,BTC-LN`. Empty offers every method the store enabled. |

A checkout setting that cannot be read (a number outside its range, an unknown speed policy, an id with a space) is refused before any call, and the error names the setting. BTCPay Server itself refuses a payment method the store has not enabled when the invoice is created.

## The server address

The address is typed by an operator and the plugin sends the merchant's API key to it, so it is checked before every call:

- It must be an absolute `https` address with no user name, password, query or fragment.
- Its host must be public. A loopback, private, link-local, shared, documentation, benchmarking, NAT64, 6to4 or otherwise
  reserved IP address (including the cloud metadata address and an IPv4 address written inside IPv6) is refused, and so is a name
  that only means something inside a network or nowhere at all: `localhost`, a name ending in `.localhost`, `.local`,
  `.localdomain`, `.internal`, `.lan`, `.intranet`, `.corp`, `.home`, `.home.arpa`, `.test`, `.example` or `.invalid`, and a name
  with no dot.
- The reason: without these checks an address typed into the settings could make the host application call services inside its
  own network, with the merchant's API key. A server that is only reachable on a private address therefore cannot be used; give it
  a public `https` name.
- The checks look at the address and its name only. The plugin does not resolve the name, so a public name that is pointed at a
  private address is not caught.
- The HTTP client follows redirects, and the plugin cannot stop a redirected request from being sent. What it does is refuse the
  answer: an answer that finally comes from another scheme, host or port than the configured server is dropped unread, and the
  call fails as a redirect.
- An answer longer than 256 KiB, for a success and a failure alike, fails the call as unreadable. An answer that announces its
  length in `Content-Length` is refused before any of its body is read; one that does not is read in steps and dropped as soon as
  it passes the limit.
- A call that gets no answer within 30 seconds fails as a transport failure. A failure keeps no inner exception, so the text of
  a connection or JSON fault can never reach a log through the exception. HTTP 429 is reported as a rate limit and 500 and above
  as a server error, so the host can tell a wait from a refusal.

A refused address stops the call before anything is sent, and the error names the setting and never repeats its value.

## Settlement

Payments settle only through the status call: the host calls `GetStatusAsync`, which reads the server's own state of the
invoice every time. The optional webhook (see "Webhook") never settles anything: it only asks the host to call the status
sooner. The manifest declares the `endpoints` capability and one callback route, and no external origin.

| BTCPay `status` | `additionalStatus` | Host status |
|---|---|---|
| `Settled` | `None` (or missing), `PaidLate` | **Paid**, if the answer passes the checks below |
| `Settled` | `PaidOver` | **Paid** for the invoice price only, if the answer passes the checks below, and a warning is logged: the payer sent more than the price, and the surplus has to be refunded in BTCPay |
| `Settled` | `Marked` | **Paid** for the full invoice price, if the answer passes the checks below, and a warning is logged: the merchant set it by hand, so no coins need have arrived |
| `Settled` | `PaidPartial`, `Invalid` or a word nobody knows | Pending, and a warning is logged: a settlement that contradicts itself is never trusted |
| `Processing`, `New`, any other word | any | Pending |
| `Expired`, `Invalid` | `PaidPartial`, `PaidLate` | Declined, and a warning is logged because money arrived and the merchant has to resolve it in BTCPay |
| `Expired`, `Invalid` | any other | Declined |

A `Settled` answer is paid only when all of these hold; otherwise it stays pending and a warning is logged:

- the invoice id in the answer equals the one the host asked about;
- the invoice currency is the configured fiat currency (an invoice priced in a coin is never trusted);
- the invoice price is a positive amount that fits the currency's minor unit exactly.

The amount reported to the host is the **fiat price of the invoice**, never what was paid in coins. A late payment that BTCPay
settles in full (`PaidLate`), an overpayment (`PaidOver`) and a settlement the merchant marked by hand in BTCPay (`Marked`, the
merchant's decision about their own money) are all reported as paid for the invoice price. A partial payment is never reported
as paid.

Status words are matched exactly, as BTCPay writes them: `settled` or `SETTLED` is not `Settled` and is read as a status nobody
knows, so it stays pending. The raw status the host receives is built from the names of the statuses the plugin understood (for
example `Settled/PaidLate`); a word it does not know shows as `Unknown`, so text chosen by the server never reaches the host.

Every warning above is written on each status read of an affected invoice. The host polls, and the plugin keeps no state between
reads, so the warning stays in the log for as long as the invoice stays in that state and stops when it leaves it.

## Refunds

A BTCPay refund is a **pull payment**: the payer claims it in their own wallet, later. The plugin therefore implements the
SDK's refund state capability (`IPaymentRefundStatePlugin`, SDK 3.19.0) and answers a refund as **pending** until it is paid out.
A host that has the capability holds the amount as reserved, shows the claim page, and asks the plugin again until the refund
is completed or failed; only then is it recorded on the invoice.

| Step | BTCPay Greenfield API | Notes |
|---|---|---|
| Find an earlier attempt | `GET /api/v1/stores/{storeId}/pull-payments?includeArchived=true` | The Greenfield refund call has no idempotency key, so the pull payment is named `Refund <refund id>` after the host's stable refund id, and a retry of the same refund id finds it here instead of creating a second one. |
| Create the refund | `POST /api/v1/stores/{storeId}/invoices/{invoiceId}/refund` | `refundVariant` `Custom` with `customAmount` (the exact refunded amount as decimal text) and `customCurrency` (the configured currency), so a partial refund and a full one are the same call. The store-scoped route makes BTCPay refuse an invoice that is not the configured store's. The answer is pending, with the pull payment's `viewLink` as the claim page. |
| Read where it stands | `GET /api/v1/pull-payments/{pullPaymentId}`, `GET /api/v1/pull-payments/{pullPaymentId}/payouts?includeCancelled=true` | The pull payment must carry this refund's name. **Completed** once the `Completed` payouts in the refund currency add up to the refunded amount; **failed** once the pull payment is archived with nothing paid and no payout open; **pending** otherwise. |

The claim page is passed on only when it is an `https` page on the configured server, with no credentials in it; otherwise the
refund is pending without a link. A pull payment archived after only a part of it was paid out stays pending and a warning is
logged on every read, because the host cannot record part of a refund: settle the rest in BTCPay Server and record it in the
panel.

The API key needs the store permissions `btcpay.store.cancreatepullpayments` (create the refund) and
`btcpay.store.canmanagepullpayments` (list the store's pull payments). The pull payment and payout reads are public routes. A
store with so many pull payments that the list is longer than the 256 KiB answer limit cannot be searched, so the refund fails and
the host keeps it for a retry; nothing is created twice.

The older `RefundAsync` overloads still refuse with `NotSupportedException`: a refund that is not done when the call returns can
only be made through the refund state capability. The routes were checked against the Greenfield API reference, not against a
real server.

## Not implemented

- **Cancelling a payment** (`IPaymentCancelPlugin`) is not offered. The only way to close an open invoice is to mark it invalid
  through the status route of the invoice, and that needs the invoice to be read first to be sure no money arrived. Between the
  read and the mark the payer can still pay, so the call could invalidate an invoice that is being paid. The status route is also
  not verified against a real server. An unpaid invoice needs no call: it
  expires on the server by itself, after `expiration_minutes` or the store's own setting.

## Webhook

BTCPay Server can notify the panel when an invoice changes, so a payment is recorded without waiting for the next check. It is
optional, and it only prompts a check: a verified webhook never marks anything paid and never carries a status. The plugin asks the
host to read the invoice (`IPluginHostPaymentApi.RequestOrderReadAsync`), and the host then calls the plugin's status call, which
reads the invoice from your server. A host that does not offer that capability gets a plain acknowledgement and the invoice
settles by the host's own schedule.

1. In your BTCPay store open Settings, Webhooks, and create a webhook.
2. As the payload URL use the callback address the panel shows for this plugin, route `/webhook`.
3. Choose the events about invoices: settled, processing, expired and invalid.
4. Set a secret and paste the same secret into the `webhook_secret` setting.

How a call is treated:

- The signature header `BTCPay-Sig` (`sha256=` and the hex HMAC SHA-256 of the raw body, keyed with the secret) is checked first,
  in constant time. A missing secret setting, a missing header or a wrong signature is answered with 400 and nothing is done.
- Then the `storeId` of the body must be the configured store and the `invoiceId` must have the shape BTCPay writes. Anything
  else that is verified is acknowledged with 200 and dropped, because a status other than 2xx only makes BTCPay send it again.
- Any other route or area is answered with 404.
- Neither the secret, the signature nor the body is ever logged.



## Install

1. Download the signed ZIP from the plugin page on the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the BTCPay Server card, enter the server address, store id and API key, save and enable.

## Set up in BTCPay Server

1. Create or pick the store that receives the payments, and note its id.
2. Under Account, Manage Account, API Keys, create a key with the permissions to create invoices and to view invoices of that
   store, and paste it into `api_key`. Add the permission to view the store settings if Test Connection should check that the store
   has a payment method enabled.
3. To be told about payments at once, create the webhook described in "Webhook".
4. Make sure the store has a wallet and a rate source that knows the configured currency, or BTCPay cannot price the invoice and
   the plugin raises its refusal.

## Testing against a server

Needs a BTCPay Server store (a test network is fine) on a public `https` name, and an API key. Create an invoice in the
configured currency, pay it, return to the panel, and check that the invoice is paid and the Gateway Transaction Log shows the
BTCPay invoice id.

## Development

Run these inside a container with the repository's `.editorconfig` in the build, never against a developer's mounted working
tree:

```bash
dotnet restore Innovayse.Hostpanel.Plugins.BtcPay.sln
dotnet build Innovayse.Hostpanel.Plugins.BtcPay.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.BtcPay.sln -c Release
```

The tests run against a fake HTTP handler that answers canned BTCPay JSON, so they need no network and no credentials. They
cover the request bodies and headers, the checkout link check, the status mapping with a capturing logger for every warning,
the exact amount conversion, the server address rules, configuration, the layer rules, and that `plugin.json` reads as the SDK
manifest, names the entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.BtcPay/
  Domain/            currencies, amounts, server address and checkout link checks, status words, checkout options, payer details, invoice reuse, invoice value type, enums
  Application/       BtcPayPaymentGateway (the entry point), status mapping, Interfaces/ (the ports: the BTCPay API, the webhook verifier and parser)
  Infrastructure/    BtcPayApiClient, request bodies, endpoints, Dtos/ (BTCPay JSON), Configuration/, Exceptions/, Webhooks/ (signature check and body reader)
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
screenshots/   the cover and three screenshots the marketplace shows (WebP, 1600 by 1000, at most 2 MiB each), shipped in the package
design/        the editable SVG source of each image (not packaged)
tests/Innovayse.Hostpanel.Plugins.BtcPay.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                            the house rules for this repository (start with rules/README.md)
.github/workflows/                                ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.
The steps, the one-time setup and the marketplace upload are the same as for the other Innovayse payment plugins and are
described in `rules/plugin.md` and in the header of `.github/workflows/release.yml`.

1. Raise `<Version>` in the project file and `version` in `plugin.json` to the same number, and add a `CHANGELOG.md` section
   headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge to `main` once `ci.yml` is green.
3. Push the tag `vX.Y.Z` on the merged commit. `release.yml` checks the versions, builds and tests, waits for a reviewer to
   approve the `release` environment, signs `Innovayse.Hostpanel.Plugins.BtcPay.dll`, `plugin.json`, `CHANGELOG.md` and
   `assets/icon.svg` and the `screenshots/` images, publishes `hostpanel-btcpay-X.Y.Z.zip` with its SHA-256 as a GitHub release and
   uploads the same zip to the plugin marketplace. The plugin id `btcpay` must already exist under the official publisher.

## Assumptions to verify against a real server

The behaviour below follows the published Greenfield API documentation of BTCPay Server and has been tested only against canned
answers. Confirm it with a store of your own before going live:

- Creating an invoice with `amount` as decimal text, `currency`, `metadata.orderId`, `metadata.itemDesc` and
  `checkout.redirectURL` is accepted, and the answer carries `id`, `checkoutLink`, `status`, `additionalStatus`, `amount` and
  `currency`. The price may be written as a JSON string or a JSON number; both are read.
- The API key goes in the `Authorization: token <key>` header, and the permissions to create invoices and to view invoices of the
  store (`btcpay.store.cancreateinvoice` and `btcpay.store.canviewinvoices`) are enough for both calls.
- `checkoutLink` is on the same host and port as the configured server address, below its path prefix, and holds the invoice id as
  a path segment (`https://host/i/{invoiceId}`). A server behind a proxy that rewrites the host would be refused.
- The invoice `status` words are `New`, `Processing`, `Expired`, `Invalid` and `Settled`, and `additionalStatus` is one of
  `None`, `PaidLate`, `PaidPartial`, `Marked`, `Invalid` and `PaidOver`.
- A payment that arrives after expiry and is settled in full shows as `Settled` with `PaidLate`, and an invoice the merchant
  settles by hand shows as `Settled` with `Marked`. If a late payment instead stays `Expired` with `PaidLate`, the plugin declines
  it and logs a warning, and the next status read reports it paid once the merchant settles it.
- `amount` and `currency` of an invoice are the fiat price and the fiat currency the invoice was created with, not the amount paid in
  coins.
- A read of an unknown invoice answers 404 with the code `invoice-not-found`, and a read in an unknown store answers a 404 with
  another code, which the plugin raises instead of declining the payment.
- The store has a rate source that knows the configured currency, otherwise creating the invoice fails and the plugin raises it.
- After paying, BTCPay brings the payer back to the redirect address the plugin sent.
- A store webhook is signed in the `BTCPay-Sig` header as `sha256=` and the hex HMAC SHA-256 of the raw body, and its body holds
  `type`, `storeId` and `invoiceId`.

## Brand assets

The BTCPay Server name and logo belong to the BTCPay Server project. The logo in
`src/Innovayse.Hostpanel.Plugins.BtcPay/assets/icon.svg` and in the images under `design/` and `screenshots/` is the official BTCPay
Server logo from the project's media repository, with its shapes and colours unchanged, used only to identify the integration.
The icon is the logo mark; the images use the logo with its wordmark, white text on dark backgrounds and black text on light ones.
Source: `https://github.com/btcpayserver/btcpayserver-media` (MIT licensed), the files `btcpay-logo.svg` (mark),
`btcpay-logo-white-txt.svg` and `btcpay-logo-black-txt.svg`, for example
`https://raw.githubusercontent.com/btcpayserver/btcpayserver-media/master/btcpay-logo.svg`. Only a `role` and a title were added
to the icon. This plugin is made and published by Innovayse.

## Security

- The API key is a `Secret` setting, kept out of logs, exception messages, URLs and `ToString`.
- Responses from BTCPay are never copied into errors: a failure carries the operation, the HTTP status and BTCPay's error code
  (kept only when it has the shape of one) and nothing else.
- Store and invoice ids are accepted only in a safe shape and are escaped before they are put in a path.
- The server address must be `https` and public, and the checkout link must lead to that server and to the new invoice.
- An answer from another address than the configured server is dropped unread, and so is an answer that announces more than
  256 KiB; an answer of unknown length is dropped as soon as it passes that size.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
- `GET /api/v1/stores/{storeId}/invoices` takes `orderId` and `take` and lists the invoices of the order number, with the same
  members as one invoice. `GET /api/v1/api-keys/current` answers `200` for any valid key and `401` for a bad one, and
  `GET /api/v1/stores/{storeId}/payment-methods` takes `onlyEnabled` and answers `403` to a key that may not read the store
  settings. The checkout members `paymentTolerance`, `expirationMinutes`, `monitoringMinutes`, `speedPolicy`,
  `defaultPaymentMethod`, `paymentMethods` and `defaultLanguage`, and the metadata member `buyerEmail`, are accepted on create.
