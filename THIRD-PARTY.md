# Third-party software

UtCY is a modified version of [v2rayN](https://github.com/2dust/v2rayN) 7.25.6 by 2dust and its contributors,
licensed under GPL-3.0. UtCY is licensed under GPL-3.0 as well. It is a separate project: the v2rayN authors do not
maintain, review or endorse it. It has been changed since December 2026. The history of this repository shows every
change with its date.

The installer also contains these programs and files, unmodified, from the
[v2rayN core bundle](https://github.com/2dust/v2rayN-core-bin). `licenses/sources.txt` in the installed folder names their
exact versions and where the source code of each is:

| Component | License | Source code |
| --- | --- | --- |
| Xray-core | MPL-2.0 (`licenses/Xray-core-MPL-2.0.txt`) | https://github.com/XTLS/Xray-core |
| sing-box | GPL-3.0-or-later with a naming clause (`licenses/sing-box.txt`) | https://github.com/SagerNet/sing-box |
| mihomo | GPL-3.0 (`LICENSE`) | https://github.com/MetaCubeX/mihomo |
| Wintun | Prebuilt binaries license (`licenses/Wintun.txt`) | https://www.wintun.net |
| cronet (`libcronet.dll`, part of sing-box) | GPL-3.0-or-later (cronet-go), BSD-3-Clause (Chromium, `licenses/cronet-Chromium.txt`) | https://github.com/SagerNet/cronet-go, https://chromium.googlesource.com/chromium/src |
| `geoip.dat`, `geosite.dat` | GPL-3.0 | https://github.com/Loyalsoldier/v2ray-rules-dat |
| `geoip-only-cn-private.dat`, `Country.mmdb` | CC-BY-SA-4.0 | https://github.com/Loyalsoldier/geoip |
| `geoip.metadb` | GPL-3.0 | https://github.com/MetaCubeX/meta-rules-dat |
| `srss/*.srs` | Made from the two lists above | https://github.com/2dust/sing-box-rules |

The IP lists include GeoLite2 data created by MaxMind, available from https://www.maxmind.com.

.NET and the libraries used by the app are listed in `licenses/dotnet-libraries.txt` in the installed folder, with the
full text of each licence. The most visible ones are Material Design In XAML Toolkit (MIT), ReactiveUI (MIT),
H.NotifyIcon (MIT), NLog (BSD-3-Clause) and SkiaSharp (MIT).

The names Xray, sing-box, mihomo, Windows and others belong to their owners. They only say here what UtCY works with.
