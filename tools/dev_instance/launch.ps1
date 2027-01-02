# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
# 確認用の BepInEx と確認用のセーブでゲームを起動し、終了後に普段のセーブへ戻す。
param(
    [string]$SaveDir = (Join-Path $env:USERPROFILE 'AppData\LocalLow\Obb Studio\Mortal'),
    [string]$Exe = (Join-Path (Split-Path $PSScriptRoot) 'Mortal.exe'),
    [string]$ProcessName = 'Mortal',
    [int]$SettleSeconds = 8,
    [switch]$RestoreOnly
)
$ErrorActionPreference = 'Stop'
$store = Join-Path $PSScriptRoot 'save-backup'
$marker = Join-Path $store 'in-progress.txt'
$bepInEx = Join-Path $PSScriptRoot 'BepInEx'
$incoming = "$SaveDir.lomdev-restore"
$outgoing = "$SaveDir.lomdev-test"
$parked = "$SaveDir.lomdev-normal"
$trash = "$SaveDir.lomdev-trash"
$devSave = Join-Path $PSScriptRoot 'saves'
$devSavePrevious = Join-Path $PSScriptRoot 'saves-previous'

function Test-Running { [bool](Get-Process -Name $ProcessName -ErrorAction SilentlyContinue) }

function Copy-Verified($from, $to) {
    if (Test-Path -LiteralPath $to) { Remove-Item -LiteralPath $to -Recurse -Force }
    & robocopy.exe $from $to /E /COPY:DAT /DCOPY:DAT /R:3 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "コピーに失敗しました: $from" }
    $lists = foreach ($root in $from, $to) {
        $base = (Get-Item -LiteralPath $root).FullName.Length
        ,@(Get-ChildItem -LiteralPath $root -Recurse -File -Force | ForEach-Object {
            $_.FullName.Substring($base) + '|' + (Get-FileHash -LiteralPath $_.FullName).Hash } | Sort-Object)
    }
    if (($lists[0] -join "`n") -cne ($lists[1] -join "`n")) { throw "コピーした内容が一致しません: $from" }
}

function Move-Retry($from, $to) {
    for ($i = 1; ; $i++) {
        try { [IO.Directory]::Move($from, $to); return }
        catch { if ($i -ge 10) { throw }; Start-Sleep -Seconds 1 }
    }
}

# ゲームの保存先から外した確認用のセーブを LoMDev へ移す。1つ前の状態も残す。
function Save-DevSave {
    if (Test-Path -LiteralPath $trash) { Remove-Item -LiteralPath $trash -Recurse -Force }
    if (Test-Path -LiteralPath $outgoing) {
        $partial = Join-Path $store 'partial'
        Copy-Verified $outgoing $partial
        if (Test-Path -LiteralPath $devSave) {
            if (Test-Path -LiteralPath $devSavePrevious) { Remove-Item -LiteralPath $devSavePrevious -Recurse -Force }
            Move-Retry $devSave $devSavePrevious
        }
        Move-Retry $partial $devSave
        # 消している途中で止まっても、欠けたセーブを次回取り込まないよう、先に名前を変える。
        Move-Retry $outgoing $trash
        Remove-Item -LiteralPath $trash -Recurse -Force
    }
}

# 普段のセーブは名前を変えて脇に置いてあるだけなので、名前を戻せば元どおりになる。
function Restore-Save {
    if (Test-Path -LiteralPath $parked) {
        Save-DevSave    # 前回の復元が途中で止まった場合の残り
        if (Test-Path -LiteralPath $SaveDir) { Move-Retry $SaveDir $outgoing }
        Move-Retry $parked $SaveDir
    }
    Write-Host '普段のセーブを戻しました。'
    Save-DevSave
    Remove-Item -LiteralPath $marker
}

$lock = $null
$code = 0
try {
    if (Test-Running) { throw '活俠傳が起動しています。終了してからもう一度開いてください。' }
    New-Item -ItemType Directory -Force -Path $store | Out-Null
    try { $lock = [IO.File]::Open((Join-Path $store 'lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
    catch { throw '確認用の起動がすでに動いています。' }
    if (Test-Path -LiteralPath $marker) {
        Write-Host '前回の終了処理が済んでいないため、先に普段のセーブを戻します。'
        Restore-Save
    }
    if (-not $RestoreOnly) {
        $preloader = Join-Path $bepInEx 'core\BepInEx.Unity.Mono.Preloader.dll'
        foreach ($need in $SaveDir, $Exe, $preloader) {
            if (-not (Test-Path -LiteralPath $need)) { throw "見つかりません: $need" }
        }
        Write-Host 'セーブを切り替えています...'
        $partial = Join-Path $store 'partial'
        Copy-Verified $SaveDir $partial
        Move-Retry $partial (Join-Path $store ('normal-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))
        Get-ChildItem -LiteralPath $store -Directory -Filter 'normal-*' | Sort-Object Name -Descending |
            Select-Object -Skip 5 | Remove-Item -Recurse -Force
        # 初回だけ普段のセーブの写しから始め、以後は確認用のセーブを使い続ける。
        if (Test-Path -LiteralPath $devSave) { Copy-Verified $devSave $incoming } else { Copy-Verified $SaveDir $incoming }
        $started = Get-Date
        [IO.File]::WriteAllText($marker, $parked)
        try {
            Move-Retry $SaveDir $parked
            Move-Retry $incoming $SaveDir
            # Steam に起動し直されると下の引数が失われるため、アプリ ID を渡して直接起動する。
            $env:SteamAppId = '1859910'
            $env:SteamGameId = '1859910'
            $arguments = '--doorstop-enabled true --doorstop-target-assembly "{0}" --doorstop-mono-dll-search-path-override "{1}"' -f
                $preloader, (Join-Path $bepInEx 'core')
            Write-Host '確認用で起動しました。ゲームを終了するまで、この画面は閉じないでください。'
            $game = Start-Process -FilePath $Exe -ArgumentList $arguments -WorkingDirectory (Split-Path $Exe) -PassThru
            $game.WaitForExit()
            do { Start-Sleep -Seconds $SettleSeconds } while (Test-Running)
        }
        finally { Restore-Save }
        $log = Get-Item -LiteralPath (Join-Path $bepInEx 'LogOutput.log') -ErrorAction SilentlyContinue
        if (-not $log -or $log.LastWriteTime -lt $started) {
            throw '確認用のMODが読み込まれた記録がありません。普段用のMODで起動した可能性があります。'
        }
    }
}
catch {
    Write-Host "エラー: $($_.Exception.Message)" -ForegroundColor Red
    if (Test-Path -LiteralPath $marker) { Write-Host '普段のセーブがまだ戻っていません。もう一度開くと戻します。' -ForegroundColor Red }
    $code = 1
}
finally { if ($lock) { $lock.Dispose() } }
exit $code
