# Third-party software

UtCY is a modified version of [v2rayN](https://github.com/2dust/v2rayN) 7.25.6 by 2dust and its contributors,
licensed under GPL-3.0. UtCY is licensed under GPL-3.0 as well. It is a separate project: the v2rayN authors do not
maintain, review or endorse it.

The installer also contains these programs and files, unmodified, from the
[v2rayN core bundle](https://github.com/2dust/v2rayN-core-bin):

| Component | License | Source code |
| --- | --- | --- |
| Xray-core | MPL-2.0 (`licenses/Xray-core-MPL-2.0.txt`) | https://github.com/XTLS/Xray-core |
| sing-box | GPL-3.0-or-later with a naming clause (`licenses/sing-box.txt`) | https://github.com/SagerNet/sing-box |
| mihomo | GPL-3.0 (`LICENSE`) | https://github.com/MetaCubeX/mihomo |
| Wintun | Prebuilt binaries license (`licenses/Wintun.txt`) | https://www.wintun.net |
| cronet (`libcronet.dll`) | BSD-3-Clause and others | https://github.com/SagerNet/cronet-go |
| EnableLoopback | Closed-source helper from the Fiddler project, passed on as v2rayN ships it | https://www.telerik.com/fiddler |
| geoip, geosite, rule sets, Country.mmdb | See the source projects | https://github.com/Loyalsoldier/v2ray-rules-dat, https://github.com/2dust/sing-box-rules |

.NET libraries used by the app are listed in `v2rayN/Directory.Packages.props`. The most visible ones are
Material Design In XAML Toolkit (MIT), ReactiveUI (MIT), H.NotifyIcon (MIT), NLog (BSD-3-Clause) and SkiaSharp (MIT).
