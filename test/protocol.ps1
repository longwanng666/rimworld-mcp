$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$port = 47832
$fake = $null

try {
    $env:RIMWORLD_MCP_PORT = "$port"
    $fake = Start-Process -FilePath node -ArgumentList @((Join-Path $PSScriptRoot 'fake-game.mjs')) -PassThru -WindowStyle Hidden
    $ready = $false
    for ($i = 0; $i -lt 50; $i++) {
        try {
            $client = New-Object System.Net.Sockets.TcpClient
            $client.Connect('127.0.0.1', $port)
            $client.Close()
            $ready = $true
            break
        } catch {
            Start-Sleep -Milliseconds 100
        }
    }
    if (-not $ready) { throw 'fake game did not start' }

    $out = Join-Path $PSScriptRoot 'protocol-out.jsonl'
    $err = Join-Path $PSScriptRoot 'protocol-err.txt'
    Remove-Item $out, $err -Force -ErrorAction SilentlyContinue
    $cmd = 'node "' + (Join-Path $root 'bridge\index.js') + '" < "' + (Join-Path $PSScriptRoot 'protocol-requests.jsonl') + '" > "' + $out + '" 2> "' + $err + '"'
    cmd.exe /d /c $cmd | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "bridge exited $LASTEXITCODE" }

    $lines = Get-Content $out -Encoding UTF8 | Where-Object { $_.Trim().Length -gt 0 }
    if ($lines.Count -ne 8) { throw "expected 8 responses, got $($lines.Count)" }
    $messages = $lines | ForEach-Object { $_ | ConvertFrom-Json }
    $init = $messages | Where-Object id -eq 1
    $list = $messages | Where-Object id -eq 2
    $world = $messages | Where-Object id -eq 3
    $draft = $messages | Where-Object id -eq 4
    $bad = $messages | Where-Object id -eq 5
    $designate = $messages | Where-Object id -eq 6

    if ($init.result.serverInfo.name -ne 'rimworld-mcp') { throw 'bad initialize' }
    if ($list.result.tools.Count -ne 42) { throw 'bad tools/list' }
    if ($world.result.content[0].text -notmatch '2\.4') { throw 'bad world_state text' }
    if ($draft.result.content[0].text -notmatch '120,95') { throw 'bad draft text' }
    if (-not $bad.result.isError) { throw 'invalid args should fail' }
    if ($bad.result.content[0].text -notmatch 'integer|x ') { throw 'bad validation text' }
    if ($designate.result.isError) { throw 'bad designate result' }

    Write-Host 'protocol: OK (6 responses, initialize, tools/list, calls, validation)'
} finally {
    if ($fake -and -not $fake.HasExited) {
        Stop-Process -Id $fake.Id -Force -ErrorAction SilentlyContinue
    }
    Remove-Item Env:RIMWORLD_MCP_PORT -ErrorAction SilentlyContinue
}
