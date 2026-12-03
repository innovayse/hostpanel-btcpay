# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.4.0] - 2026-12-02

A minor release; `minHostVersion` is now 0.12.0 and the SDK moves from 3.11.0 to 3.19.0.

### Added

- Refunds (#1093). The gateway implements `IPaymentRefundStatePlugin` of SDK 3.19.0. `StartRefundAsync` creates a pull payment through `POST /api/v1/stores/{storeId}/invoices/{invoiceId}/refund` (`refundVariant` `Custom`, the exact refunded amount in the configured currency) and answers it as pending, with the pull payment's claim page when that page is an `https` page on the configured server. The pull payment is named `Refund <refund id>` after the host's stable refund id, and the store's pull payments are searched for that name first, so a retry of the same refund id never creates a second one. `GetRefundStateAsync` reads the pull payment and its payouts: completed once the completed payouts in the refund currency cover the amount, failed once the pull payment is archived with nothing paid and no payout open, pending otherwise. A pull payment archived after a partial payout stays pending and logs a warning, because the host cannot record part of a refund.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0 and `minHostVersion` is 0.12.0, the first host release that ships it.
- The older `RefundAsync` overloads still refuse with `NotSupportedException`; their message now says that a refund is made only through the refund state capability.
- The API key needs `btcpay.store.cancreatepullpayments` and `btcpay.store.canmanagepullpayments` for refunds.

## [1.3.0] - 2026-11-21

A minor release; `minHostVersion` stays 0.8.0 and the SDK stays at 3.11.0. The webhook read request and the name, phone number and country of the payer need a host that supports them; on any other host they do nothing.

### Added

- An optional store webhook. The manifest now declares the `endpoints` capability and the callback route `POST /webhook`, and a new optional secret setting `webhook_secret` holds the secret of the webhook created in BTCPay Server. The `BTCPay-Sig` signature (`sha256=` and the hex HMAC SHA-256 of the raw body) is checked in constant time, then the store id must be the configured one and the invoice id must have the shape BTCPay writes. A verified webhook only asks the host to read the invoice (`IPluginHostPaymentApi.RequestOrderReadAsync`); it never marks anything paid and never carries a status. A missing secret, a missing header or a wrong signature is answered with 400, a verified webhook the plugin does not act on is acknowledged with 200, and any other route is answered with 404. Neither the secret, the signature nor the body is logged. With no secret saved the route refuses every call and payments are recorded by the host's regular check, exactly as before. Needs a host that offers `IPluginHostPaymentApi`; a host without it gets a plain acknowledgement.
- The name, phone number and country of the payer are sent in the invoice metadata as `buyerName`, `buyerPhone` and `buyerCountry`, next to `buyerEmail`. A name has its control characters removed and is cut to 100 characters, a phone number is kept only as a plain number of at most 32 characters, and a country only as two ASCII letters in upper case; anything else is left out. None of them is logged. They need a host that fills the new `PaymentInstruction` members of SDK 3.11.0.

### Changed

- The README names the missing SDK capabilities (a pending refund result and a way to declare that a plugin makes no refunds) as the reason refunds stay unsupported.

## [1.2.0] - 2026-11-21

A minor release; `minHostVersion` is now 0.8.0 and the SDK moves from 3.7.0 to 3.11.0.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0. The plugin uses `PluginMoney` from the SDK, and it no longer overrides the old `RefundAsync(string, long, CancellationToken)`, which only the SDK 3.11.0 gives a default body. On a host with an older SDK that member is abstract, so the plugin would fail to load.
- Invoice amounts are written and read with `PluginMoney` of the SDK. The plugin's own amount conversion and the minor unit digits of its currency list are removed, so the digits of a currency now come from the SDK. The currency list stays, because it is the list offered in the manifest, and it keeps the numeric code the host sends.
- The old `RefundAsync(string, long, CancellationToken)` override is removed, because it only refused. The SDK now gives that overload a default body that refuses too. `RefundAsync(RefundInstruction, CancellationToken)` still refuses with the same message.

## [1.1.0] - 2026-11-20

A minor release; `minHostVersion` is unchanged and the SDK stays at 3.7.0.

### Added

- Optional checkout settings, sent in the `checkout` object of every invoice: `payment_tolerance`, `expiration_minutes`,
  `monitoring_minutes`, `speed_policy`, `default_payment_method` and `payment_methods`. A small payment tolerance keeps a
  shortfall caused by network fees from ending as a partial payment that is declined. An empty setting sends nothing, so
  existing installs behave as before, and a value that cannot be read is refused before any call.
- The language of the payer is sent as `checkout.defaultLanguage` and the e-mail address of the payer as
  `metadata.buyerEmail`, when the host passes them and they have a usable shape. The address is never logged.
- Test Connection (`IPluginStatus`): the API key is checked with `GET /api/v1/api-keys/current`, and the store with
  `GET /api/v1/stores/{storeId}/payment-methods?onlyEnabled=true`, so a store without a connected wallet shows up there and
  not at checkout. A key that may not read the store settings is degraded, not unavailable.
- Before an invoice is created the store is asked for the invoices of the order number. An open invoice of the same price
  and currency is handed to the payer again, so a retry after a timeout leaves no orphan invoice.
- An overpaid settlement is logged as a warning that says the surplus has to be refunded in BTCPay. It is still reported
  paid for the invoice price.

### Fixed

- `CurrencyCode` no longer throws for a currency setting the plugin cannot price in, which broke the host while it listed
  gateways. It answers no code and `AcceptsCurrency` refuses every currency, as the Coinbase plugin does. Starting a
  payment still refuses with a message that names the currency.

### Tests

- The new settings, the lookup and reuse of an invoice, the status report, the overpayment warning, the currency answers
  and the new endpoints and wire members are covered, with a recorded query on the fake server.

## [1.0.1]

### Changed

- Built against `Hostpanel.Sdk` 3.7.0 (the pin moved from 3.5.0).
- The API client uses the SDK `PluginHttp` for the bounded call with its deadline, the bounded read of the body and the
  check of the host that answered, and no longer keeps its own copies. A refused or dropped connection, a call past its
  deadline and an answer from another address arrive as a `PluginHttpException` and are mapped to the plugin's own
  failure kinds in one place. The warning for such a failure now names the fault instead of the exception type. The
  tests add `PluginHttpContract.AssertRedirectIsNotFollowedAsync`.
- The README and the 1.0.0 notes now say what `RefundAsync` does: both overloads return a task that fails with
  `NotSupportedException`, they do not throw when called. The behaviour did not change.
- The tests pin the public constructor the host calls: it asks the host factory for the HTTP client named `btcpay`, and
  the calls of a gateway time out on the clock the gateway was given. The test that read the private clock field by
  reflection is gone, since the system clock has no effect a test can observe.
- Three statements that fit on one line of 120 characters are no longer split.

## [1.0.0] - 2026-11-12

### Added

- First release: a BTCPay Server payment gateway built on `Hostpanel.Sdk` 3.5.0 that talks to the merchant's own server through the Greenfield API.
- Start a payment: an invoice for the exact fiat amount of the host invoice, in the configured currency, with the order number and description as metadata. The checkout link BTCPay returns must be `https`, carry no credentials, be on the configured server and name the invoice just created.
- Read the status: `Settled` is paid only when the answer names the requested invoice, the configured currency and a positive price that fits the minor unit exactly. The price is the fiat price of the invoice, never what was paid in coins. A late or overpaid settlement is paid; a merchant marked settlement is paid and a warning is logged, because no coins need have arrived; a settlement BTCPay marks as partial or invalid, or words in a way nobody knows, stays pending and a warning is logged. Status words are matched exactly, so `settled` is not `Settled`, and the raw status handed to the host is built from the names of the statuses the plugin understood, with `Unknown` for any other word. `Expired` and `Invalid` are declined, with a warning when money arrived for them. Everything else is pending.
- A truly unknown invoice (404 with the `invoice-not-found` code) is declined. Any other failure, an unknown store included, is raised so the host asks again.
- Refunds are not made by the plugin. A BTCPay refund is a pull payment the payer claims, so both `RefundAsync` overloads return a task that fails with `NotSupportedException` and call nothing.
- The server address must be an absolute `https` address without user info, query or fragment, and its host must be public: loopback, private, link-local, documentation, benchmarking, NAT64, 6to4 and otherwise reserved addresses, and names that only resolve inside a network or nowhere at all (`.test`, `.example`, `.invalid`), are refused. An answer that finally comes from another scheme, host or port than the configured server, and an answer that announces more than 256 KiB, is dropped unread; one of unknown length is dropped as soon as it passes that size. Also refused: the 6to4 relay block, Teredo and the local-use NAT64 block.
- A call that gets no answer in 30 seconds fails as a transport failure, on a clock the tests can drive. A failure keeps no inner exception. HTTP 429 and 500 and above are raised as a rate limit and a server error, never as a refusal.
- No webhook: payments settle through the host's status polling, which reads the server's own state each time.
- Settings: server address, store ID, API key and currency, with English, Russian and Armenian labels.
- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- The plugin icon, the cover and the screenshots use the official BTCPay Server logo, with its shapes and colours unchanged.
