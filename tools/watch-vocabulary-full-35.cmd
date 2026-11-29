@echo off
powershell -NoProfile -Command "$p='E:\PROJECTS\JapaneseAI\context\vocabulary-full-35\worker.log'; while (!(Test-Path -LiteralPath $p)) { Write-Host 'Waiting for worker log...'; Start-Sleep 3 }; Get-Content -LiteralPath $p -Encoding UTF8 -Tail 30 -Wait"
