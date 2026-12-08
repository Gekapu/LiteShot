@echo off
chcp 65001 > nul
echo Сборка LiteShot.exe...
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /optimize+ /win32icon:app.ico /out:LiteShot.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /codepage:65001 *.cs
if %errorlevel% == 0 (
    echo Готово! Файл LiteShot.exe успешно собран.
) else (
    echo Ошибка при сборке!
)
pause