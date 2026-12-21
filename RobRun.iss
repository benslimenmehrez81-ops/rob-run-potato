; Build with Inno Setup 6.3+ (free): produces dist\Setup.exe from the self-contained publish folder.
[Setup]
AppName=ROB RUN - POTATO GRAPHICS PRO
AppVersion=1.0.0
AppPublisher=ROB RUN
DefaultDirName={autopf}\ROB RUN
DefaultGroupName=ROB RUN
OutputDir=..\dist
OutputBaseFilename=Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
UninstallDisplayIcon={app}\RobRun.exe

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\ROB RUN"; Filename: "{app}\RobRun.exe"
Name: "{commondesktop}\ROB RUN"; Filename: "{app}\RobRun.exe"

[Run]
Filename: "{app}\RobRun.exe"; Description: "Launch ROB RUN"; Flags: nowait postinstall skipifsilent
