@echo off
powershell -NoProfile -Command "$p='E:\PROJECTS\JapaneseAI\context\vocabulary-run-10000\worker.log'; while (!(Test-Path -LiteralPath $p)) { Write-Host 'Waiting for worker log...'; Start-Sleep 3 }; Get-Content -LiteralPath $p -Encoding UTF8 -Tail 30 -Wait"
