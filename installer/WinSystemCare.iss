; ملف إعداد المثبّت الرسمي لأداة صيانة النظام (Inno Setup 6)
; يدعم كلاً من المثبّت الرسمي الكامل (WinSystemCare-Setup) والمثبّت الرسمي الخفيف (WinSystemCare-Light-Setup)
; واجهة عربية أصلية (RTL) متوافقة بالكامل مع قارئ الشاشة NVDA

#ifndef MyAppVersion
  #define MyAppVersion "1.7.2"
#endif

#ifndef PublishDir
  #define PublishDir "..\publish\installed"
#endif

#ifndef OutputDir
  #define OutputDir "..\release-assets"
#endif

#ifndef OutputBaseName
  #define OutputBaseName "WinSystemCare-Setup"
#endif

#ifndef EditionSuffixAr
  #define EditionSuffixAr ""
#endif

#ifndef ArabicIslFile
  #define ArabicIslFile "Arabic.isl"
#endif

[Setup]
AppId={{A8E9423B-5C3D-4B21-9A77-28C4197D6E10}
AppName=أداة صيانة النظام{#EditionSuffixAr}
AppVersion={#MyAppVersion}
AppVerName=أداة صيانة النظام{#EditionSuffixAr} {#MyAppVersion}
AppPublisher=Firas Aldemashqi
AppPublisherURL=https://github.com/firas-aldemashqi/win-system-care
AppSupportURL=https://github.com/firas-aldemashqi/win-system-care/issues
AppUpdatesURL=https://github.com/firas-aldemashqi/win-system-care/releases
DefaultDirName={autopf}\WinSystemCare
DefaultGroupName=أداة صيانة النظام
AllowNoIcons=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes
CloseApplicationsFilter=WinSystemCare.exe
RestartApplications=no
UninstallDisplayName=أداة صيانة النظام
UninstallDisplayIcon={app}\WinSystemCare.exe
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany=Firas Aldemashqi
VersionInfoProductName=أداة صيانة النظام (WinSystemCare)
VersionInfoDescription=مثبّت أداة صيانة النظام لنظام ويندوز

[Languages]
Name: "arabic"; MessagesFile: "{#ArabicIslFile}"

[Tasks]
Name: "desktopicon"; Description: "إنشاء اختصار على سطح المكتب"; GroupDescription: "خيارات إضافية:"

[InstallDelete]
#ifdef IsLightInstaller
Type: files; Name: "{app}\coreclr.dll"
#endif

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\أداة صيانة النظام"; Filename: "{app}\WinSystemCare.exe"
Name: "{group}\إلغاء تثبيت أداة صيانة النظام"; Filename: "{uninstallexe}"
Name: "{autodesktop}\أداة صيانة النظام"; Filename: "{app}\WinSystemCare.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WinSystemCare.exe"; Description: "تشغيل أداة صيانة النظام الآن"; Flags: nowait postinstall skipifsilent
Filename: "{app}\WinSystemCare.exe"; Flags: nowait skipifnotsilent; Check: ShouldLaunchAfterSilentUpgrade

[UninstallRun]
; تنظيف مهام المجدول التلقائي الخاصة بالأداة عند إلغاء التثبيت (بصيغة نظيفة بدون تشفير)
Filename: "powershell.exe"; Parameters: "-NoProfile -NonInteractive -Command ""Get-ScheduledTask -TaskPath '\WinSystemCare\' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue"""; Flags: runhidden; RunOnceId: "RemoveWinSystemCareTasks"

[Code]
function ShouldLaunchAfterSilentUpgrade: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(ParamStr(I), '/LAUNCHAFTER') = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;
