@echo off
python -X utf8 "%~dp0resume-vocabulary-full-35.py"
set "VOCAB_RESUME_EXIT=%errorlevel%"
if not "%VOCAB_RESUME_EXIT%"=="0" echo Resume failed. Check the message above and the worker logs.
exit /b %VOCAB_RESUME_EXIT%
