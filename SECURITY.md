# Security

## Report a problem

Please use [Report a vulnerability](https://github.com/Utady/UtCY/security/advisories/new) and not a public issue. Leave out
your own server addresses, ids and subscription links. Only the latest version gets fixes.

A problem that is also in v2rayN, Xray, sing-box or mihomo should be reported there as well.

## How UtCY protects you

- Updates come over HTTPS from the releases on GitHub. An installer that does not match its published SHA-256 is not run.
- A new core is compared with its published hash if there is one, and tried with your configuration before it is used.
- The control port of sing-box and mihomo is only open to your own computer, and needs a password that is new at every
  start. This does not cover a complete sing-box configuration or template of your own, which is used as it is.

## What you should know

- The installer is not signed. Compare its SHA-256 with the one on the release page.
- UtCY lives in a folder that your Windows user can write to, like v2rayN. When it runs as administrator, for TUN or at
  the start of Windows, a harmful program that already runs under your user could replace files there and get the same
  rights. Do not let UtCY start with Windows as administrator on a computer you do not trust.
- An update "with proxy" of a subscription, a core or the rule files is tried without the proxy when that does not answer,
  so that you can still get new servers. The other side then sees your own address.
- The servers and the subscription links are saved in `guiConfigs` without encryption. Do not share this folder.
