; ملف إعداد المثبّت الرسمي لأداة صيانة النظام (Inno Setup 6)
; يدعم كلاً من المثبّت الرسمي الكامل (WinSystemCare-Setup) والمثبّت الرسمي الخفيف (WinSystemCare-Light-Setup)
; واجهة عربية أصلية (RTL) متوافقة بالكامل مع قارئ الشاشة NVDA

#ifndef MyAppVersion
  #define MyAppVersion "2.0.3"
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
UsePreviousTasks=yes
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
ChangesAssociations=yes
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
; تنظيف مكتبات وملفات التشغيل القديمة بالكامل قبل نسخ ملفات الإصدار الجديد (مع الحفاظ على ملفات إلغاء التثبيت unins*.*)
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\*.xml"
Type: files; Name: "{app}\WinSystemCare.exe"
Type: files; Name: "{app}\edition.txt"
Type: filesandordirs; Name: "{app}\runtimes"
; إذا ألغى المستخدم خيار اختصار سطح المكتب أثناء إعادة التثبيت، يُزال الاختصار القديم تلقائياً
Type: files; Name: "{autodesktop}\أداة صيانة النظام.lnk"; Check: not WizardIsTaskSelected('desktopicon')

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; ربط امتداد النسخة الاحتياطية المحمية للتعريفات (.wscdrv) بمستكشف الملفات وقائمة الزر الأيمن / زر التطبيقات
Root: HKLM; Subkey: "Software\Classes\.wscdrv"; ValueType: string; ValueName: ""; ValueData: "WinSystemCare.DriverBackup"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKLM; Subkey: "Software\Classes\.wscdrv\OpenWithProgids"; ValueType: string; ValueName: "WinSystemCare.DriverBackup"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.DriverBackup"; ValueType: string; ValueName: ""; ValueData: "نسخة احتياطية محمية لتعريفات أداة صيانة النظام"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.DriverBackup\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\WinSystemCare.exe,0"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.DriverBackup\shell"; ValueType: string; ValueName: ""; ValueData: "open"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.DriverBackup\shell\open"; ValueType: string; ValueName: ""; ValueData: "استعادة التعريفات عبر أداة صيانة النظام"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.DriverBackup\shell\open"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\WinSystemCare.exe,0"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.DriverBackup\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\WinSystemCare.exe"" ""%1"""

; ربط امتداد ملفات المهام المجدولة (.wsctasks) بمستكشف الملفات وقائمة الزر الأيمن / زر التطبيقات مع إزالة نظيفة كاملة عند إلغاء التثبيت
Root: HKLM; Subkey: "Software\Classes\.wsctasks"; ValueType: string; ValueName: ""; ValueData: "WinSystemCare.ScheduledTasks"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKLM; Subkey: "Software\Classes\.wsctasks\OpenWithProgids"; ValueType: string; ValueName: "WinSystemCare.ScheduledTasks"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.ScheduledTasks"; ValueType: string; ValueName: ""; ValueData: "ملف مهام مجدولة لأداة صيانة النظام"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.ScheduledTasks\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\WinSystemCare.exe,0"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.ScheduledTasks\shell"; ValueType: string; ValueName: ""; ValueData: "open"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.ScheduledTasks\shell\open"; ValueType: string; ValueName: ""; ValueData: "استيراد المهام عبر أداة صيانة النظام"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.ScheduledTasks\shell\open"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\WinSystemCare.exe,0"
Root: HKLM; Subkey: "Software\Classes\WinSystemCare.ScheduledTasks\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\WinSystemCare.exe"" ""%1"""

[Icons]
Name: "{group}\أداة صيانة النظام"; Filename: "{app}\WinSystemCare.exe"
Name: "{group}\إلغاء تثبيت أداة صيانة النظام"; Filename: "{uninstallexe}"
Name: "{autodesktop}\أداة صيانة النظام"; Filename: "{app}\WinSystemCare.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WinSystemCare.exe"; Description: "تشغيل أداة صيانة النظام الآن"; Flags: nowait postinstall skipifsilent
Filename: "{app}\WinSystemCare.exe"; Flags: nowait skipifnotsilent; Check: ShouldLaunchAfterSilentUpgrade
Filename: "{app}\WinSystemCare.exe"; Parameters: "--minimized"; Flags: nowait skipifnotsilent; Check: ShouldLaunchMinimizedAfterSilentUpgrade

[UninstallRun]
; تنظيف جميع مهام المجدول التلقائي ومجلد \WinSystemCare الفارغ من Windows Task Scheduler عند إلغاء التثبيت
Filename: "powershell.exe"; Parameters: "-NoProfile -NonInteractive -Command ""Get-ScheduledTask -TaskPath '\WinSystemCare\' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue; try {{ $svc = New-Object -ComObject Schedule.Service; $svc.Connect(); $svc.GetFolder('\').DeleteFolder('WinSystemCare', 0) } catch {{}"""; Flags: runhidden; RunOnceId: "RemoveWinSystemCareTasks"

[Code]
const
  UninstallRegKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{A8E9423B-5C3D-4B21-9A77-28C4197D6E10}_is1';

var
  GInstalledVersion: string;
  GIsExistingInstall: Boolean;
  GVersionCompare: Integer;

function HasCommandLineSwitch(const SwitchName: string): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(ParamStr(I), SwitchName) = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function ShouldLaunchAfterSilentUpgrade: Boolean;
begin
  Result := HasCommandLineSwitch('/LAUNCHAFTER');
end;

function ShouldLaunchMinimizedAfterSilentUpgrade: Boolean;
begin
  Result := HasCommandLineSwitch('/LAUNCHMINIMIZED');
end;

function ParseVersionPart(var S: string): Integer;
var
  DotPos: Integer;
  PartStr: string;
begin
  DotPos := Pos('.', S);
  if DotPos > 0 then
  begin
    PartStr := Copy(S, 1, DotPos - 1);
    Delete(S, 1, DotPos);
  end
  else
  begin
    PartStr := S;
    S := '';
  end;
  Result := StrToIntDef(Trim(PartStr), 0);
end;

function CompareVersionStrings(V1, V2: string): Integer;
var
  I, P1, P2: Integer;
begin
  Result := 0;
  for I := 1 to 4 do
  begin
    P1 := ParseVersionPart(V1);
    P2 := ParseVersionPart(V2);
    if P1 < P2 then
    begin
      Result := -1;
      Exit;
    end
    else if P1 > P2 then
    begin
      Result := 1;
      Exit;
    end;
  end;
end;

function InitializeSetup(): Boolean;
var
  CurrentSetupVer, Msg: string;
  DefBtn: Integer;
begin
  Result := True;
  GInstalledVersion := '';
  GIsExistingInstall := False;
  GVersionCompare := 0;

  if RegQueryStringValue(HKLM, UninstallRegKey, 'DisplayVersion', GInstalledVersion) and
     (Trim(GInstalledVersion) <> '') then
  begin
    GIsExistingInstall := True;
    CurrentSetupVer := '{#MyAppVersion}';
    GVersionCompare := CompareVersionStrings(CurrentSetupVer, GInstalledVersion);

    if not WizardSilent then
    begin
      if GVersionCompare > 0 then
      begin
        Msg :=
          'أداة صيانة النظام مثبّتة حالياً على جهازك بالإصدار ' + GInstalledVersion + '.' + #13#10 +
          'هل تريد تحديثها الآن إلى الإصدار ' + CurrentSetupVer + '؟' + #13#10#13#10 +
          'سيقوم المعالج تلقائياً بتنظيف المكتبات والملفات القديمة غير المستخدمة واستبدالها بملفات الإصدار الجديد مع الحفاظ على إعداداتك ومهامك المجدولة.';
        DefBtn := MB_DEFBUTTON1;
      end
      else if GVersionCompare = 0 then
      begin
        Msg :=
          'أداة صيانة النظام مثبّتة بالفعل على جهازك بنفس الإصدار (' + GInstalledVersion + ').' + #13#10 +
          'هل تريد إعادة تثبيتها وتنظيف وإصلاح ملفاتها الآن؟';
        DefBtn := MB_DEFBUTTON1;
      end
      else
      begin
        Msg :=
          'يوجد على جهازك إصدار أحدث من أداة صيانة النظام (' + GInstalledVersion + ').' + #13#10 +
          'هل تريد حقاً استبداله بالإصدار الأقدم (' + CurrentSetupVer + ')؟';
        DefBtn := MB_DEFBUTTON2;
      end;

      if MsgBox(Msg, mbConfirmation, MB_YESNO or DefBtn) <> IDYES then
      begin
        Result := False;
        Exit;
      end;
    end;
  end;
end;

procedure InitializeWizard();
begin
  if GIsExistingInstall and (GVersionCompare > 0) then
  begin
    WizardForm.WelcomeLabel1.Caption := 'تحديث أداة صيانة النظام إلى الإصدار {#MyAppVersion}';
    WizardForm.WelcomeLabel2.Caption :=
      'تم اكتشاف الإصدار ' + GInstalledVersion + ' مثبّتاً على جهازك.' + #13#10#13#10 +
      'سيقوم هذا المعالج بترقية الأداة إلى الإصدار {#MyAppVersion} وتنظيف الملفات والمكتبات القديمة تلقائياً مع الحفاظ الكامل على إعداداتك.' + #13#10#13#10 +
      'اضغط «التالي» للمتابعة، أو «إلغاء الأمر» للخروج.';
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: string;
begin
  if (CurUninstallStep = usPostUninstall) and (not UninstallSilent) then
  begin
    DataDir := ExpandConstant('{localappdata}\WinSystemCare');
    if DirExists(DataDir) then
    begin
      if MsgBox(
        'هل تريد أيضاً حذف إعداداتك المحفوظة وسجل التنفيذ من:' + #13#10 +
        DataDir + #13#10#13#10 +
        'اختر «لا» إذا كنت تنوي إعادة تثبيت الأداة لاحقاً بنفس إعداداتك.',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(DataDir, True, True, True);
      end;
    end;
  end;
end;
