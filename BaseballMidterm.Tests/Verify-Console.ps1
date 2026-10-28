$ErrorActionPreference = 'Stop'
$workspace = Split-Path -Parent $PSScriptRoot
$executable = Join-Path $workspace 'BaseballMidterm\bin\Release\net10.0\BaseballMidterm.exe'
if (-not (Test-Path -LiteralPath $executable)) { throw '請先以 Release 建置方案。' }
$testRoot = Join-Path $workspace ('TestResults\console-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null

function Invoke-Prototype([string] $DataDirectory, [string[]] $Inputs, [string] $LogName) {
    $start = [System.Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $executable
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.StandardInputEncoding = [System.Text.UTF8Encoding]::new($false)
    $start.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $start.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $start.ArgumentList.Add('--data-dir')
    $start.ArgumentList.Add($DataDirectory)
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $start
    [void] $process.Start()
    $outputTask = $process.StandardOutput.ReadToEndAsync()
    $errorTask = $process.StandardError.ReadToEndAsync()
    foreach ($line in $Inputs) { $process.StandardInput.WriteLine($line) }
    $process.StandardInput.Close()
    if (-not $process.WaitForExit(15000)) { $process.Kill(); throw '主控台驗證逾時。' }
    $output = $outputTask.GetAwaiter().GetResult() + $errorTask.GetAwaiter().GetResult()
    [System.IO.File]::WriteAllText((Join-Path $testRoot $LogName), $output)
    $result = @{ ExitCode = $process.ExitCode; Output = $output }
    $process.Dispose()
    return $result
}

function Assert-Check([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw $Message }
}

$data = Join-Path $testRoot 'normal-data'
$inputs = @('abc', '1', '2', '測試新秀', 'abc', '1', '50', '101', '70',
    '3', '19', '修改後球員', '', '', '4', '修改後', '0',
    '2', '', '', '', '', '1', '2', 'bad', '7', '8', '8', '8', '8', '8', '8',
    '3', '', '1', '0')
$first = Invoke-Prototype $data $inputs '01-full-flow.txt'
Assert-Check ($first.ExitCode -eq 0) '完整操作結束碼不是 0。'
Assert-Check ($first.Output.Contains('此背號已使用') -and $first.Output.Contains('輸入錯誤')) '未看到輸入驗證訊息。'
$players = Get-Content -LiteralPath (Join-Path $data 'players.json') -Raw | ConvertFrom-Json
$games = @(Get-Content -LiteralPath (Join-Path $data 'games.json') -Raw | ConvertFrom-Json)
Assert-Check ($players.Count -eq 19 -and $players[18].Name -eq '修改後球員' -and $players[18].Number -eq 50 -and $players[18].BattingSkill -eq 70) '球員新增或修改未正確儲存。'
Assert-Check ($games.Count -eq 1 -and $games[0].AwayScore -eq 1 -and $games[0].HomeScore -eq 0 -and $games[0].Events.Count -eq 7) '比賽比分或事件存檔錯誤。'
Write-Output 'PASS 真實主控台新增、修改、輸入驗證、一局比賽、統計與儲存'

$second = Invoke-Prototype $data @('1', '4', '修改後', '0', '3', '', '1', '0') '02-restart.txt'
Assert-Check ($second.ExitCode -eq 0 -and $second.Output.Contains('修改後球員') -and $second.Output.Contains('藍鯨隊 1：0 紅鷹隊') -and $second.Output.Contains('1 HR')) '重新啟動後查詢不一致。'
Write-Output 'PASS 關閉後重新載入球員與比賽詳細紀錄'

$failureData = Join-Path $testRoot 'save-failure-data'
New-Item -ItemType Directory -Path (Join-Path $failureData 'games.json') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $data 'players.json') -Destination $failureData
$failure = Invoke-Prototype $failureData @('2', '', '', '', '', '1', '2', '7', '8', '8', '8', '8', '8', '8', '3', '', '1', '0') '03-save-failure.txt'
Assert-Check ($failure.ExitCode -eq 0 -and $failure.Output.Contains('儲存失敗') -and $failure.Output.Contains('尚未儲存') -and $failure.Output.Contains('1 筆紀錄尚未存入檔案')) '存檔失敗未保留待存紀錄。'
Write-Output 'PASS 存檔失敗仍可查詢待存比賽，離開時顯示未存提示'

$brokenData = Join-Path $testRoot 'broken-data'
New-Item -ItemType Directory -Path $brokenData | Out-Null
[System.IO.File]::WriteAllText((Join-Path $brokenData 'games.json'), '{broken')
$broken = Invoke-Prototype $brokenData @() '04-broken-file.txt'
Assert-Check ($broken.ExitCode -eq 1 -and $broken.Output.Contains('無法啟動') -and $broken.Output.Contains('不會覆寫損壞資料')) '損壞資料未受控退出。'
Assert-Check ((Get-Content -LiteralPath (Join-Path $brokenData 'games.json') -Raw) -eq '{broken') '損壞檔案遭修改。'
Write-Output 'PASS 損壞紀錄受控顯示錯誤，原檔未被覆寫'

$eof = Invoke-Prototype $data @('2') '05-input-end.txt'
Assert-Check ($eof.ExitCode -eq 0 -and $eof.Output.Contains('輸入已結束')) '輸入結束處理錯誤。'
Write-Output 'PASS 操作中輸入結束可正常退出'
Write-Output "驗證紀錄：$testRoot"
