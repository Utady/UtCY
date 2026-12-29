<p align="center"><img src="v2rayN/v2rayN/Resources/Logo.png" width="96" alt="UtCY logo"></p>
<h1 align="center">UtCY</h1>
<p align="center">A Windows client for Xray, sing-box and mihomo, with the features of v2rayN and a new interface.</p>
<p align="center"><a href="https://github.com/Utady/UtCY/releases/latest"><b>Download the installer</b></a> · <a href="#فارسی">فارسی</a></p>

![UtCY, dark theme](docs/dark.png)

UtCY is a modified version of [v2rayN](https://github.com/2dust/v2rayN) 7.25.6 by 2dust and its contributors. It is a
separate project, and the v2rayN authors do not maintain or endorse it. If something is wrong in UtCY, please report it
here and not to them.

## What is different from v2rayN

- **New interface.** Menus are in a sidebar, and the active server, TUN, system proxy, routing and speed are together at
  the top. That bar is dark green while TUN is on, and the ping is a large coloured badge in it. In the list each server
  has a smaller badge, easy to read in every theme and on the selected server too.
- **Kill Switch.** Choose the apps that must never connect without the VPN. If it drops, they get no internet until it
  is back. See [below](#kill-switch).
- **Named subscriptions.** Paste a subscription link and give it a name right there, or leave the name empty.
- **Show Log.** One tick in the sidebar hides the log, and the server list takes its place.
- **Eight colour themes.** Navy + Orange, Dark, Light, Violet, Emerald, Sky, Ruby and Sand, or the choice of Windows.
  What is selected or switched on has the strong colour of the theme.
- **Right-to-left layout in Persian.** On the first start UtCY uses the language of your Windows regional
  format if it is available. You can change it under Theme.
- **ByPass.** A page of its own for per-app rules, with two modes: the apps you pick skip the VPN, or only the
  apps you pick use it. Add installed or running apps, a program file, a name, or a whole game folder.
  With TUN on, the apps that skip the VPN [stay online when its server is down](#bypass-while-the-server-is-down).
- **A server for each app.** On the ByPass page an app can also use a server of its own, for example the browser one in the
  Netherlands and a chat app one in Germany, while everything else stays on the main server.
- **Servers in groups.** The All list is grouped by subscription, and servers without one are under No Sub.
  Each group is a drawer that can be closed and moved up or down, and UtCY remembers which ones were closed.
  The tab of a single subscription looks the same. Right-click a subscription to edit it, or to update only that one with or without the proxy.
- **A list that fits the window.** The columns adapt to the width of the window, so the name, type and ping of a server
  are always in view. In a small window the less important columns step aside.
- **Safer updates.** A new core is downloaded, compared with its published hash and tried with your configuration before
  it replaces the old one. If anything fails, the old one stays. Rule files are checked one by one.
- **A closed control port.** The local port that controls sing-box and mihomo needs a password that is new at every start,
  so a website open in the browser cannot read or change the settings of the core.
- **Less memory in the tray.** See the numbers below.
- **One installer, small updates.** Cores and rule files are included in the installer. Later updates replace only the
  files of the app itself (about 11 MB instead of more than 100 MB), and keep your servers, settings, cores and rule files.

The protocols, subscriptions, routing, DNS, policy groups, speed tests, hotkeys and backups are the ones from v2rayN.
Only two things are missing: the promotion link in the menu, and the closed-source tool that lets Store apps use a local
proxy. The menu entry for it opens the page of its maker.

| | |
| --- | --- |
| ![Navy and orange theme](docs/navy.png) | ![Persian](docs/farsi.png) |
| ![Light theme](docs/light.png) | ![The ByPass page](docs/bypass.png) |

## Install

1. Download `UtCY-Setup-x64.exe` (not `UtCY-Update-x64.exe`, which only updates an installed UtCY) from [Releases](https://github.com/Utady/UtCY/releases/latest).
2. Run it. It installs for your user account and does not need administrator rights.
   If an older UtCY is installed, it is found and replaced. Your servers and settings stay.

You need 64-bit Windows 10 (1809) or later. TUN asks for administrator rights when you turn it on.

**Windows may show "Windows protected your PC".** The installer is not signed, because a signing certificate costs money.
You can compare its SHA-256 with the one on the release page, or build it yourself. To continue, choose
*More info → Run anyway*.

### Moving from v2rayN

1. In v2rayN: Settings → Backup and Restore → Backup to local.
2. Exit v2rayN from its tray icon. The two apps use the same ports and TUN adapter, so do not run them together.
3. In UtCY: Settings → Backup and Restore → Restore from local.

## Kill Switch

Optional, in the sidebar. It works while TUN is on: UtCY adds one outbound rule per chosen app to Windows Firewall. The
rule blocks every connection of that app to the internet that does not leave through the VPN, so there is no moment in
which a drop has to be noticed first. The local network and the local proxy port keep working.

![The Kill Switch page](docs/killswitch.png)

- When you turn TUN off or exit UtCY, the rules are removed and the apps connect normally.
- After a crash or a restart of Windows the rules are still there. The apps stay blocked until TUN is on again, or until
  you press *Allow internet* in UtCY.
- Windows Firewall has to be on. UtCY tells you if it is not.
- It knows the address of the TUN from the settings, or from the `fake-ip-range` of a Clash config. If you use a full config
  template with a TUN of your own, give it the address from the settings.
- An app that ByPass sends directly does not use the VPN, so there is nothing to protect. UtCY marks such apps.

To remove the rules without UtCY, run this as administrator:

```
netsh advfirewall firewall delete rule name="UtCY Kill Switch"
```

## ByPass while the server is down

An app that skips the VPN connects directly, but it also has to look up names such as `example.com`. Windows does that for
most apps in one service of its own, so UtCY cannot see which app a question comes from, and sends all of them through the
VPN server. If the server gives no answer within a few seconds, UtCY asks your direct DNS server instead.

- The apps in the ByPass list stay online. All other apps still connect only through the VPN, so they wait for the server.
- During that time your direct DNS server can see the names that any app looks up, also the ones of apps that use the VPN
  or the Kill Switch. While the VPN server answers, it sees none of them.
- This works with the sing-box TUN, which is the default (*Legacy TUN Protect*). It is off when no app skips the VPN, and
  when you have written the DNS settings of sing-box yourself.

## Memory

Measured with the same 500 servers and settings, hardware acceleration off (the default), and Xray running. Private
memory of the app itself, without the cores:

| | v2rayN 7.25.6 | UtCY 1.0.0 |
| --- | --- | --- |
| Window open | 139 MB | 139 MB |
| Hidden in the tray | 135 MB | 112 MB |

The numbers differ from computer to computer, so compare the two columns. Processor use while idle is close to zero in
both. Connection speed depends on the cores, which are the same programs in both apps.

## Build

You need the .NET 10 SDK, [Inno Setup](https://github.com/jrsoftware/issrc/releases) and `v2rayN-windows-64.zip` from the
[core bundle](https://github.com/2dust/v2rayN-core-bin).

```powershell
git clone --recursive https://github.com/Utady/UtCY
cd UtCY
./tools/build-installer.ps1 -CoreBundle C:\path\to\v2rayN-windows-64.zip -Iscc "C:\path\to\ISCC.exe"
```

The bundle can be behind the cores. `-Cores` takes a folder with the zip files of their own releases, see the script.

The Linux and macOS project of v2rayN is still in the source tree, but UtCY does not build or test it.

## License

[GPL-3.0](LICENSE), like v2rayN. Included programs are listed in [THIRD-PARTY.md](THIRD-PARTY.md). UtCY comes without any
warranty. Please follow the laws of the place you are in when you use it.

## Security

Please report a security problem [in private](SECURITY.md), not as an issue.

---

<div dir="rtl">

## فارسی

UtCY یک کلاینت ویندوز برای Xray، sing-box و mihomo است. همهٔ قابلیت‌های v2rayN را دارد و رابط کاربری آن از نو طراحی شده است.

این برنامه رایگان و بدون هیچ ضمانتی است و مسئولیت استفادهٔ قانونی از آن با کاربر است. UtCY نسخهٔ تغییریافتهٔ [v2rayN](https://github.com/2dust/v2rayN) 7.25.6 است و پروژه‌ای جداست. سازندگان v2rayN در نگهداری آن نقشی ندارند، پس مشکلات UtCY را همین‌جا گزارش کنید.

**تفاوت‌ها:** رابط جدید با هشت تم رنگی (از جمله سرمه‌ای + نارنجی)، چیدمان راست‌به‌چپ برای فارسی، صفحهٔ «ByPass» با دو حالت (برنامه‌های انتخابی از VPN رد نشوند، یا فقط همان‌ها از VPN استفاده کنند)، وصل ماندن برنامه‌های ByPass وقتی سرور VPN قطع است، امکان انتخاب سرور جدا برای هر برنامه، دسته‌بندی سرورها بر اساس اشتراک، مصرف حافظهٔ کمتر وقتی برنامه کنار ساعت است، Kill Switch (اگر VPN قطع شود، برنامه‌های انتخابی اینترنت ندارند)، نام‌گذاری اشتراک هنگام Paste، نمایش بزرگ و رنگی پینگ، پنهان کردن لاگ با یک تیک، آپدیت‌های کم‌حجم (حدود ۱۱ مگابایت)، و یک فایل نصب که همه‌چیز داخل آن است.

**نصب:** فایل `UtCY-Setup-x64.exe` را از [صفحهٔ انتشار](https://github.com/Utady/UtCY/releases/latest) بگیرید و اجرا کنید. چون فایل امضای دیجیتال پولی ندارد، ممکن است ویندوز هشدار بدهد. در این صورت *More info* و بعد *Run anyway* را بزنید.

**انتقال از v2rayN:** در v2rayN از بخش پشتیبان‌گیری یک نسخهٔ محلی بگیرید، از v2rayN کاملاً خارج شوید و همان فایل را در UtCY بازیابی کنید. این دو برنامه را همزمان اجرا نکنید.

</div>
