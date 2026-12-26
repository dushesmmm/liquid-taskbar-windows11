# Contributing

[По-русски](CONTRIBUTING.ru.md)

Send a pull request. Say what you change and why, and add before and after pictures if the look changes. For something big, open an issue first so the work isn't wasted.

## Build and test

You need Windows 11 x64 and .NET SDK 8.

```powershell
dotnet build src -c Release
src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe --try
powershell -ExecutionPolicy Bypass -File tools\check.ps1
```

With `--try` the bar stands next to the Windows taskbar and does not hide it. Only one bar can run at a time, so quit the installed one first: right-click, "Quit".

The checks are in `tools` and print in Russian. `check.ps1` looks at the glass, memory and load, `check-start.ps1` at Start and search, `check-look.ps1` at sizes and quick settings, `check-apps.ps1` at apps. `check-shell.ps1` really hides the Windows taskbar.

## Translate

1. Copy `src/Languages/en.txt` to `<code>.txt`, for example `de.txt`.
2. Put the language's own name after `Русский =`, then translate the text to the right of each ` = `. The left side is the Russian text from the code, leave it as is. Keep `{0}` too.
3. Build and run `tools\check-lang.ps1 -Lang de`. It opens the panels and saves them to `shots\lang-de.png`, so you can see whether everything fits.

The installer uses the same file.

## Code

- A file is up to 300 lines and does one job.
- A comment says why it is done this way. Russian or English.
- New labels go through `T("...")` in Russian, with a line in every file in `src/Languages`.
- [docs/GOTCHAS.md](docs/GOTCHAS.md) lists the Windows traps we hit. It is in Russian, but worth a machine translation before you touch windows or graphics.
- No changes to system files, no injecting into other processes, no admin rights, no telemetry.
