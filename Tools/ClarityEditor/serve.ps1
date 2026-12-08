# Serves the Clarity editor page on this computer and lets it read and save one file: the game's own
# Assets/Resources/Dialogue/Clarity.json. For rewriting her lines in a browser while the game runs, without
# installing the page as an app.
#
#   powershell -ExecutionPolicy Bypass -File Tools\ClarityEditor\serve.ps1
#
# then open http://localhost:5180/ . Close the window, or press Ctrl+C, to stop it.
#
# It answers this computer only. It reads and saves nothing but that one file, refuses a save that is not her
# script, and takes file requests only from the page it served itself: each run has its own key.
param([int]$Port = 5180, [string]$Project = "")

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Web
$utf8 = New-Object System.Text.UTF8Encoding($false)
$invariant = [Globalization.CultureInfo]::InvariantCulture

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Project) { $Project = Join-Path $here "..\.." }
$Project = [IO.Path]::GetFullPath($Project).TrimEnd('\')
$page = Join-Path $here "index.html"
$script = [IO.Path]::GetFullPath((Join-Path $Project "Assets\Resources\Dialogue\Clarity.json"))
if (-not (Test-Path -LiteralPath $page -PathType Leaf)) { throw "The editor page is missing: $page" }
if (-not (Test-Path -LiteralPath $script -PathType Leaf)) { throw "There is no script at $script" }

# The folder as the page shows it: under the home folder it is written with ~, so no user name is on screen.
$shown = $Project
$home_ = $env:USERPROFILE.TrimEnd('\')
if ($Project.StartsWith($home_ + '\', [StringComparison]::OrdinalIgnoreCase)) { $shown = '~' + $Project.Substring($home_.Length) }
$shown = $shown -replace '\\', '/'

$random = New-Object byte[] 24
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($random)
$key = -join ($random | ForEach-Object { $_.ToString("x2") })

# What the page finds in place of the desktop app: the same three file calls, sent here with this run's key.
$standIn = @'
<script>
(() => {
  const key = "__KEY__";
  try { localStorage.setItem("clarity-lines.project", __PROJECT__); } catch { /* the page falls back to its default */ }
  const call = async (what, path, body) => {
    let response;
    try {
      response = await fetch("/fs/" + what + "?path=" + encodeURIComponent(path), {
        method: body === undefined ? "GET" : "POST",
        headers: { "X-Clarity-Key": key },
        body,
        cache: "no-store",
      });
    } catch {
      throw new Error("ECONNREFUSED: the editor's local server is not running. Start it again, then reload this page.");
    }
    const text = await response.text();
    if (!response.ok) throw new Error(text || "EIO: the editor's local server answered " + response.status);
    return text;
  };
  const desktop = Object.freeze({
    install: { state: async () => "unavailable" },
    permissions: { state: async () => "granted", request: async () => ({ "full-access": "granted" }), manage: async () => {} },
    app: { dock: { setIcon: async () => ({ written: false }) } },
    fs: {
      readFile: (path) => call("read", path),
      writeFile: (path, data) => call("write", path, String(data)),
      stat: async (path) => JSON.parse(await call("stat", path)),
    },
  });
  window.claude = { use: async (name) => (name === "desktop" ? desktop : null) };
})();
</script>
'@
$standIn = $standIn.Replace("__KEY__", $key).Replace("__PROJECT__", (ConvertTo-Json $shown -Compress))

# The path the page asked for, in full. Anything that is not the script is treated as not there.
function Resolve-Asked([string]$asked) {
  if (-not $asked) { return "" }
  $path = $asked -replace '/', '\'
  if ($path -eq '~' -or $path.StartsWith('~\')) { $path = $env:USERPROFILE.TrimEnd('\') + $path.Substring(1) }
  try { return [IO.Path]::GetFullPath($path) } catch { return "" }
}

$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
$origin = "http://localhost:$Port"
Write-Host "Clarity editor: $origin/"
Write-Host "Saving to $script"

try {
  while ($listener.IsListening) {
    $context = $listener.GetContext()
    $request = $context.Request
    $response = $context.Response
    $status = 200
    $type = "text/plain; charset=utf-8"
    $body = $utf8.GetBytes("")
    try {
      $route = $request.Url.AbsolutePath
      $method = $request.HttpMethod
      if ($route -eq "/" -or $route -eq "/index.html") {
        if ($method -ne "GET") { $status = 405 }
        else {
          $html = [IO.File]::ReadAllText($page, $utf8)
          $at = $html.IndexOf("<head>")
          if ($at -lt 0) { throw "the editor page has no head" }
          $body = $utf8.GetBytes($html.Substring(0, $at + 6) + $standIn + $html.Substring($at + 6))
          $type = "text/html; charset=utf-8"
        }
      }
      elseif ($route -like "/fs/*") {
        $from = $request.Headers["Origin"]
        if ($request.Headers["X-Clarity-Key"] -cne $key -or ($from -and $from -ne $origin)) {
          $status = 403
          $body = $utf8.GetBytes("ESTALE: this page is from an earlier run of the editor. Reload it.")
        }
        elseif (-not [string]::Equals((Resolve-Asked ([System.Web.HttpUtility]::ParseQueryString($request.Url.Query)["path"])), $script, [StringComparison]::OrdinalIgnoreCase)) {
          $status = 404
          $body = $utf8.GetBytes("ENOENT: this editor opens only the script of the project it was started in")
        }
        elseif ($route -eq "/fs/read" -and $method -eq "GET") {
          $body = [IO.File]::ReadAllBytes($script)
        }
        elseif ($route -eq "/fs/stat" -and $method -eq "GET") {
          $file = Get-Item -LiteralPath $script
          $ms = ($file.LastWriteTimeUtc - [datetime]'1970-01-01').TotalMilliseconds.ToString("F3", $invariant)
          $body = $utf8.GetBytes("{`"mtimeMs`": $ms, `"size`": $($file.Length)}")
        }
        elseif ($route -eq "/fs/write" -and $method -eq "POST") {
          $buffer = New-Object IO.MemoryStream
          $request.InputStream.CopyTo($buffer)
          $data = $buffer.ToArray()
          $sheet = $null
          if ($data.Length -gt 0 -and $data.Length -le 2MB) {
            try { $sheet = $utf8.GetString($data).TrimStart([char]0xFEFF) | ConvertFrom-Json } catch { $sheet = $null }
          }
          if ($null -eq $sheet -or $null -eq $sheet.scenes -or @($sheet.scenes).Count -eq 0) {
            $status = 400
            $body = $utf8.GetBytes("EINVAL: that is not Clarity's script, so nothing was saved")
          }
          else {
            [IO.File]::WriteAllBytes($script, $data)
            $body = $utf8.GetBytes("ok")
          }
        }
        else { $status = 405 }
      }
      else { $status = 404 }
    }
    catch {
      $status = 500
      $body = $utf8.GetBytes("EIO: " + $_.Exception.Message)
    }
    finally {
      try {
        $response.StatusCode = $status
        $response.ContentType = $type
        $response.Headers["Cache-Control"] = "no-store"
        $response.Headers["X-Content-Type-Options"] = "nosniff"
        $response.ContentLength64 = $body.Length
        $response.OutputStream.Write($body, 0, $body.Length)
      } catch { }
      try { $response.Close() } catch { }
    }
  }
}
finally {
  $listener.Stop()
}
