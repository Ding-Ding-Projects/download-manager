# Accounts, proxies and reconnect

Open **Accounts, proxies** from the side rail, or search the command palette (`Ctrl+Shift+F`) for "Manage accounts", "Set up proxies" or "Reconnect now". A search field with a `.*` toggle filters accounts by name, host and user name.

## Accounts

An account signs every link check and every download on its host and the host's subdomains, after JDownloader's account manager. The first enabled account that covers a host is used.

| Sign in with | Sent as |
| --- | --- |
| User name and password | `Authorization: Basic`, only over HTTPS (or to this PC) |
| API token | `Authorization: Bearer <token>` |
| Browser cookie | A `Cookie` header copied from a signed-in browser |
| Custom header | Any header name and value, such as `X-Api-Key` |

Secrets are saved encrypted with Windows data protection for the current Windows user, so another user or PC cannot read them from the settings file; such an account loads with an empty secret and asks for it again. .NET drops the `Authorization` header when a download redirects to another host. Accounts do not yet run host-specific sign-in flows, premium traffic checks or account rotation, which JDownloader's site plugins do.

## Proxies

After JDownloader's proxy manager, **Connect** chooses how downloads, link checks and site rule requests reach the internet:

- **Use the Windows proxy settings** (the default, and the behavior before this setting existed),
- **Connect directly**, ignoring the Windows settings, or
- **Use the proxies below**: the first enabled proxy whose host list matches is used, and hosts no proxy lists connect directly.

Each proxy has a type (HTTP, SOCKS5 or SOCKS4), a host and port, an optional user name and password, and the hosts it is used for, one per line: `*` for every host, `example.com` for that host and its subdomains, or a wildcard such as `*.cdn.example`. Passwords are encrypted with Windows data protection like account secrets. Changes apply to new connections at once. Download machines, the router reconnect and connections to this PC never use a proxy. Runtime behavior is unverified.

## Reconnect

Many home connections receive a new internet address when the router reconnects. When reconnect is on, it runs either:

- **a program or script**, such as a router's command-line tool, which must finish within two minutes with exit code 0, or
- **a router page**, a GET or POST request to an address such as `http://192.168.1.1/reconnect`. An account for that host signs the request.

Afterwards the app waits up to the chosen number of seconds (5 to 600) for the internet to answer again. Reconnects run one at a time and at most the chosen number of times per hour (1 to 60).

With **Reconnect when a host makes downloads wait** on, a download that gets HTTP 429, or a `Retry-After` longer than 30 seconds, triggers a reconnect and then retries at once. Other downloads that hit the limit at the same time join the same reconnect. If the reconnect fails or is skipped, the download falls back to its normal retry delay. Reconnect results appear as notifications.

**Save and reconnect now** saves the form and reconnects immediately.

## Status

Accounts, encrypted storage and reconnect are in source and build in CI. Runtime behavior, including real routers, is unverified.
