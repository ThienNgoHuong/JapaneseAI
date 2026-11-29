@echo off
powershell -NoProfile -Command "Get-Content -LiteralPath 'E:\PROJECTS\JapaneseAI\context\vocabulary-run-100\worker.log' -Tail 30 -Wait"
