# SN-12C for Windows

A Windows recreation of the Hewlett-Packard HP-12C financial calculator, written in C# and
WPF. It is a port of [SN-12C for macOS](https://github.com/GigaRip/SN12C).

![The SN-12C](Screenshots/front.png)

SN-12C is an independent reimplementation, written from scratch. It contains no HP ROM,
firmware or other HP code, and it is not a product of, or affiliated with, Hewlett-Packard.

## What it does

- **Arithmetic.** RPN stack with LSTx, in true decimal arithmetic with a ten-digit mantissa
  and two-digit exponent. FIX 0 to 9 and scientific display, and the mantissa on `f` `PREFIX`.
- **Functions.** `yˣ`, `1/x`, `√x`, `eˣ`, `LN`, `FRAC`, `INTG`, `RND`, `n!`, `%`, `Δ%` and `%T`.
- **Time value of money.** `n`, `i`, `PV`, `PMT` and `FV`, each stored or solved for, with
  BEGIN and END, `12×` and `12÷`, odd periods, and the `C` compound-interest setting.
- **Loans, cash flows and bonds.** `AMORT`, `INT`, `NPV`, `IRR` with `CFo`, `CFj` and `Nj`,
  bond `PRICE` and `YTM`, and `SL`, `SOYD` and `DB` depreciation.
- **Calendar.** `DATE` and `ΔDYS` in M.DY and D.MY, with the day of the week.
- **Statistics.** `Σ+` and `Σ−` into R1 to R6, mean, weighted mean, standard deviation, the
  linear estimates and the correlation coefficient.
- **Programming.** Keystroke programs of up to 99 lines, taken from the storage registers
  seven lines at a time, with `GTO`, `x≤y`, `x=0`, `PSE`, `SST`, `BST` and the `MEM` display.
- **Continuous memory.** The calculator's state is saved between launches.

## Using it

- **Move it** by dragging anywhere on the case.
- **Right-click** for the menu: About, Check for Updates, Minimize, Key Click and Quit
  (Ctrl+W).
- **Type on the keyboard.** Digits, `.`, `+`, `-`, `*` and `/` are their own keys; Enter is
  `ENTER`, Backspace or Delete is `CLx`, and Space is `R/S`. `f` and `g` are the shift keys,
  `s` is `STO`, `r` is `RCL`, `e` is `EEX` and `n` is `CHS`. Holding a key holds the
  calculator's key.

## Turn it over

Click the badge and the calculator flips to show the quick-reference label from the back
of the real one: worked examples for dates, simple interest, amortization, bonds and
depreciation, and where the statistics are kept. Click the back to turn it face up again.

![The back of the SN-12C, with its quick-reference label](Screenshots/back.png)

## How it is checked

The engine in `SN12C.Engine` is a file-for-file port of the Swift one, and it is tested
against the same recordings. Those were made by running HP's own HP-12C firmware on a
processor simulator and noting the display after every key; they hold only keys and the
displays that resulted. `SN12C.Engine.Tests` replays all 3,400 sequences and compares
every display.

The Mac project's README lists the two places where the engine is known to differ from
the firmware. They apply here too.

`SN12C.App.Tests` works the window itself: clicking keys, the PC keyboard, held keys,
the flip and running a program.

## Not done yet

- No screen-reader support.
- Arial stands in for the Mac version's Helvetica, so the legends are close to the Mac's
  but not identical.

## Requirements

- Windows 10 or later
- The .NET 10 SDK to build

## Building

```powershell
dotnet build
```

```powershell
dotnet test
```

```powershell
dotnet run --project SN12C.App
```

The screenshots above are drawn by the app itself; the names after the folder are keys
to press first:

```powershell
dotnet run --project SN12C.App -- --render Screenshots d1 d2 d3 d4 d5 dot d6 d8 enter
```

## Updates

An installed copy looks for a newer version a few seconds after it starts and once a day
after that. It downloads what it finds and installs it when the calculator is next
closed. **Check for Updates** in the menu looks at once and offers to restart. A copy run
from a build folder has no updater, and its menu has no such command.

The calculator's memory and settings are kept in `%APPDATA%\SN12C`, apart from the
installed app, so they survive updates and reinstalling.

## Release builds

Releases are packaged with [Velopack](https://velopack.io) and signed with Azure Artifact
Signing. Each script lists its one-time prerequisites at the top.

`build-release.ps1` runs the tests and builds a signed installer into `artifacts\releases`
without publishing anything. The installed app carries its own .NET.

```powershell
.\build-release.ps1
```

```powershell
.\build-release.ps1 -NoSign
```

`release.ps1` publishes a release: it needs a clean, pushed checkout and release notes in
`ReleaseNotes\<version>.md`, builds as above, uploads the installer, the update packages
and the feed to Cloudflare R2, tags the commit and creates the GitHub release. With no
version it takes the next patch after the published one.

```powershell
.\release.ps1 0.1.1
```

To try an update before publishing it, point an installed copy at a folder of packages
with the `SN12C_UPDATE_FEED` environment variable.

## License

MIT or Apache 2.0, at your option. See `LICENSE-MIT` and `LICENSE-APACHE`.
