@echo off
powershell -NoProfile -Command "$p='E:\PROJECTS\JapaneseAI\context\vocabulary-run-100-02\worker.log'; while (!(Test-Path -LiteralPath $p)) { Write-Host 'Waiting for worker log...'; Start-Sleep 3 }; Get-Content -LiteralPath $p -Tail 30 -Wait"
