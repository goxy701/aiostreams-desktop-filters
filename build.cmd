@echo off
setlocal
cd /d "%~dp0"
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" set "csc=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
for %%i in ("%csc%") do set "fx=%%~dpi"
set "args=/nologo /lib:%fx%WPF /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /resource:Wizard.xaml,Wizard.xaml /platform:anycpu /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /optimize+ /r:System.Security.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /resource:providers.json,providers.json /resource:services.js,services.js /resource:filters.js,filters.js /resource:starter.json,starter.json Filters.cs Catalog.cs CatalogFeed.cs Starter.cs DesktopDownload.cs WindowsInstall.cs Wizard.cs"
if /i "%1"=="test" (
  "%csc%" /target:exe /main:Tests /out:Tests.exe %args% Tests.cs
) else (
  "%csc%" /target:winexe /win32icon:Setup.ico /out:DesktopFilters.exe %args%
)
exit /b %errorlevel%
