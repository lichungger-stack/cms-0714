# Environment specifics (this machine)

Read this before running commands here, or when a command fails in a way that looks like an
application bug. Several traps below produce a **400** or a silent pass that reads as a real
defect and isn't.

## Toolchain

- **Judge success by exit code** (`$LASTEXITCODE` in PowerShell), never the console text — this
  machine's .NET output is Traditional Chinese (`建置成功` = build succeeded, `已通過` = tests passed).
- `ng` is not on PATH; the CLI is at `C:\Users\Admin\AppData\Roaming\npm\ng.cmd`, and `node` lives
  in `C:\Program Files\nodejs`. Prepend both to `$env:Path` before invoking.
- `ng test` defaults to a **visible** Chrome and will hang headless — always pass
  `--browsers=ChromeHeadless` (or add a `karma.conf.js` defaulting to it).
- Two .NET SDKs are installed (9.0.314, 10.0.300); `src/global.json` pins builds to 9.0.x.
- **`python` is the Windows Store stub** (`…/WindowsApps/python`) — it prints nothing and exits
  non-zero, so a `python … && next-command` chain dies *silently* and can read as a passing
  result. Script with `node` instead.
- Git Bash `/tmp/...` paths don't resolve for Windows-native tools (`node`, `curl -o` consumers);
  pass full `C:/...` paths when the producer and consumer are different tool families.

## Traps that look like app bugs

- **Don't send CJK through a Windows binary's argv from Git Bash.** `curl -d '{"keyword":"網路"}'`
  arrives mangled and the API answers **400** (`The JSON value could not be converted to
  System.String`). Write the body to a UTF-8 file and use `curl --data-binary @file`. Nearly all
  data here is Chinese, so this bites any hand-testing of `POST /query`.
- **Don't return a `byte[]` request body through a PowerShell function.** PowerShell unrolls the
  array on return, so `-Body (J $payload)` sends `Object[]` and every POST answers **400** —
  including ones that succeed when the same bytes are inlined at the call site. Inline
  `[Text.Encoding]::UTF8.GetBytes($json)` in each `Invoke-WebRequest`/`Invoke-RestMethod` call
  (or return `,$bytes`). Bites any scripted smoke test.
- **A running `dotnet run` locks `CMS.API.dll`/`.exe`**, so a rebuild fails with MSB3021/MSB3027 —
  not a code error. Stop the server first, or build to a throwaway dir with
  `-p:BaseOutputPath=<scratch>/` to verify compilation without touching the lock.
- **`ng build` warns the initial bundle is over the 500 kB `maximumWarning`** (~510 kB) since the
  FeaturedPromoItem board pulled PrimeNG autocomplete internals into shared chunks. It still
  exits 0 — the warning is expected, not a regression you introduced. Raise the budget in
  `angular.json` if it grates. Course's `qrcode` dependency is **not** what pushed it over: it
  is imported from a lazy route, so it lands in that chunk, not the initial bundle.
