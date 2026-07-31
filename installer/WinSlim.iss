; WinSlim 安装包脚本（Inno Setup 6）
; 先运行 scripts\publish.ps1 生成 publish\ 目录，再用 Inno Setup 编译本脚本。

#define MyAppName "WinSlim"
#define MyAppVersion "1.0.0"
#define MyAppExeName "WinSlim.exe"

[Setup]
AppId={{7E4B9A2C-51D3-4F8E-9C6A-2D14B8E7A310}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
OutputDir=output
OutputBaseFilename=WinSlim-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
; 清理系统级缓存需要管理员权限
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
SetupIconFile=..\WinSlim.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
; 安装向导框架文案用官方默认语言文件；任务/运行等自定义文案均为中文
Name: "default"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "..\publish\WinSlim.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\Rules\rules.json"; DestDir: "{app}\Rules"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "立即运行 {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; 卸载时不删除 %ProgramData%\WinSlim（隔离区索引/日志/设置），避免误删用户可还原的数据
