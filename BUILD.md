# M0 — 로컬 개발 및 테스트

Runway Skylines는 현재 **v0.0.1 UI 프로토타입**입니다. 도시 화면 왼쪽 상단의 비행기 아이콘을 눌러 메뉴를 열고 닫을 수 있도록 구현했습니다. 실제 비행 기능은 없습니다. 이 빌드는 PDX에 게시하지 않습니다.

## 준비
- Windows에서 Cities: Skylines II와 게임의 Options → Modding 공식 모딩 도구가 설치된 상태를 사용합니다. 현재 목표 게임 버전은 1.7.0f1입니다.
- .NET SDK, Git, Node.js 18 이상 및 npm이 필요합니다.
- 게임을 완전히 종료한 뒤 순서대로 실행합니다. 오류가 나면 다음 명령은 실행하지 말고 메시지를 공유하세요.

## 처음 받는 경우 (PowerShell)

```powershell
Set-Location C:\CS2Modding
git clone https://github.com/enversel/Runway_Skylines.git
Set-Location C:\CS2Modding\Runway_Skylines
```

기존에 클론했다면 clone 대신 기존 저장소에서 git pull --ff-only를 실행합니다.

```powershell
dotnet build .\RunwaySkylines.csproj -c Debug
Set-Location .\UI
npm.cmd ci --ignore-scripts
npm.cmd test
```

테스트는 게임 SDK 없이도 JS 번들 등록·열기/닫기 및 바인딩 이름을 확인합니다. 실제 게임 동작을 대체하지 않습니다.

```powershell
$modsPath = $env:CSII_LOCALMODSPATH
if (-not $modsPath) { $modsPath = [Environment]::GetEnvironmentVariable('CSII_LOCALMODSPATH','User') }
if (-not $modsPath) { $modsPath = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Mods' }
$env:RUNWAY_SKYLINES_UI_OUTPUT = Join-Path $modsPath 'RunwaySkylines'
npm.cmd run build
Get-ChildItem -LiteralPath $env:RUNWAY_SKYLINES_UI_OUTPUT
```

DLL과 `RunwaySkylines.mjs`, `RunwaySkylines.css`가 동일한 모드 폴더에 있어야 합니다. **반드시 C#을 먼저, UI를 나중에 빌드**합니다. 뒤에서 C#을 다시 빌드하면 UI가 삭제될 수 있으므로 UI 배포도 반복합니다.

## 실게임 점검 (아직 확인되지 않음)

1. 개발용 플레이셋에서 Runway Skylines 로컬 빌드만 사용합니다. 중복된 구버전은 비활성화합니다. 저장본 복사본으로 진입하세요.
2. 도시 화면 왼쪽 상단에 비행기 아이콘이 한 개 나타나는지, 일반 게임 버튼과 나란히 동작하는지 확인하십시오.
3. 아이콘을 눌러 Runway Skylines 패널을 열고, 자유비행 기능이 비활성화된 상태인지 확인합니다.
4. ×, 도시로 돌아가기, 아이콘 재클릭으로 각각 닫고 다시 열어봅니다. 패널 밖 일반 도시 UI 조작이 가능해야 합니다.
5. 저장본을 다시 로드하거나 메뉴로 돌아갔다 다른 도시를 여세요. 패널이 닫혀 시작하며 버튼 중복, 저장본 변화, 카메라/도시 입력 변화가 없어야 합니다.
6. 오류가 나면 게임을 종료하고 다음 로그를 공유하십시오.

```powershell
$log = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\RunwaySkylines.Mod.log'
Get-Content -LiteralPath $log -Tail 100
```

로그의 예상 항목: `Runway Skylines loaded. M0 UI prototype.`, `Runway Skylines UI bindings registered.`, `Runway Skylines menu opened.`, `Runway Skylines menu closed.`.
