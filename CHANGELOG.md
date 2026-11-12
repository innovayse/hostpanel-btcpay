# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
