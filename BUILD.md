# M1 — 로컬 개발 및 테스트

Runway Skylines v0.1.0은 개발용 자유비행 프로토타입입니다. PDX 게시용 빌드가 아닙니다.

## 게임 없이 실행하는 검사

.NET 8 SDK와 Node.js 18 이상이 필요합니다. 저장소 루트에서 실행합니다.

```powershell
dotnet run --project .\Tests\FlightTests.csproj -c Release
Set-Location .\UI
npm.cmd ci --ignore-scripts
npm.cmd test
Set-Location ..
```

C# 검사는 본체와 같은 Flight 소스, 기체 리소스, 지형 교차, 배치 단계, 조작, 공력, 이착륙, 프레임률별 결과를 확인합니다. UI 검사는 번들을 만들어 모의 CS2 바인딩으로 화면 전환과 트리거를 확인합니다. 전체 DLL과 실제 게임의 입력 및 카메라 동작은 아래 절차로 별도 확인합니다.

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

UI 테스트가 끝나면 같은 UI 디렉터리에서 다음 명령을 실행합니다.

```powershell
$modsPath = $env:CSII_LOCALMODSPATH
if (-not $modsPath) { $modsPath = [Environment]::GetEnvironmentVariable('CSII_LOCALMODSPATH','User') }
if (-not $modsPath) { $modsPath = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Mods' }
$env:RUNWAY_SKYLINES_UI_OUTPUT = Join-Path $modsPath 'RunwaySkylines'
npm.cmd run build
Get-ChildItem -LiteralPath $env:RUNWAY_SKYLINES_UI_OUTPUT
```

DLL과 `RunwaySkylines.mjs`, `RunwaySkylines.css`가 동일한 모드 폴더에 있어야 합니다. **반드시 C#을 먼저, UI를 나중에 빌드**합니다. 뒤에서 C#을 다시 빌드하면 UI가 삭제될 수 있으므로 UI 배포도 반복합니다.

## 최신 변경본 실게임 재점검

### 옵션 변경 테스트

- 설정 → Mods → Runway Skylines에서 비행 조작 11개와 비행 사운드 볼륨이 표시되는지 확인합니다.
- 기본 W/S, T/G, Q/E, A/D, F, L, P가 기존과 같은지 확인한 후 비행 출력 증가·시점 전환·배치 회전 키를 각각 임시 변경합니다. 화면 안내와 실제 조작이 일치하는지, 도시 일반 관리에서는 모드 키가 도시 기능을 가로채지 않는지 확인합니다.
- 비행 사운드 볼륨 0%에서 엔진 및 활주 효과음이 꺼지고, 50% 및 100%에서 복원되는지 확인합니다. 재시작 후 키/볼륨이 유지되는지, 비행 조작 초기화 버튼이 기존 키를 복원하는지 확인합니다.
- 3인칭에서 가까운 줌(최소 8m, 기본 21m, 최대 72m) 및 HUD 상태값(FLAPS/GEAR UP·DOWN, BANK deg, VIEW, MODE)의 글자 깨짐 여부를 확인합니다. 로그에 `Player aircraft RSM4: 109672 vertices, 172459 triangles (gear included), atlas 4096x3072, mask 2048x1536, paint=HDRP/Lit, shadowPass=True, glass=HDRP/Lit.`가 찍히는지 확인합니다.

### 조종과 기체 외관

- 지상에서 정지한 채 마우스를 옮긴 후 5초간 기다려 조준점이 유지되는지 확인합니다. 이륙 후 충분한 고도에서 좌우로 한 번씩 마우스를 움직이고 손을 떼어 기체의 뱅크 진입, 목표 추적, 수평 복귀를 확인합니다. 작은 좌우 수정에서는 뱅크가 작고 흔들림이 줄어야 하며, 큰 선회 도중 반대 방향으로 마우스를 움직이면 화면의 목표가 즉시 새 입력을 따라가야 합니다. 우클릭으로 목표를 해제하고 시야를 복원할 때 기수가 튀지 않아야 합니다.
- 맑은 낮에 그림자를 켜고 주변 바닐라 오브젝트의 그림자가 뚜렷하게 보이는 평탄한 곳에서 배치, 1인칭 저공비행, 3인칭 기체의 지면 그림자를 비교합니다. 밤이나 비가 오는 장면으로 그림자 작동 여부를 단정하지 않습니다. 미표시 시 스크린샷과 `Aircraft shadow:` 로그를 제출합니다. `sun=not assigned`는 다른 방향광이 없다는 뜻이 아닙니다. P와 L을 번갈아 눌러 이중 그림자나 기수 앞에 잘못 붙은 바퀴 부품이 없는지 확인합니다. 노란 안내선은 그림자가 없어야 합니다.
- 3인칭 8m에서 태양을 옆에 두고 기체를 선회시킵니다. 동체가 날개에 드리우는 그림자, 도장의 넓고 약한 반사, 금속 부품의 광택, 유리 너머의 좌석과 불투명한 프레임을 확인합니다. 로그의 shadowPass는 셰이더 지원 여부만 나타냅니다.

### RSM4와 입력 복귀 검사

- 배치 화면에서 기본 UI와 조작 안내를 서로 다른 조합으로 설정하고 m와 ft를 번갈아 확인합니다. 비행 HUD와 중앙 녹색 수평선은 남고, 종료 후 도시 UI는 원상 복구되어야 합니다. 기본 UI 숨김은 Game 슬롯의 같은 부모 아래에 있는 다른 모드 표시에도 영향을 줄 수 있습니다.
- 지상에서 꼬리바퀴와 두 주바퀴의 접지, 활주 시 회전, 공중에서의 감속을 확인합니다. 교량에서도 확인합니다. 3인칭에서 우클릭을 누르고 돌리면 콕핏이 화면 중앙에 있어야 합니다. F와 L을 중간에 다시 눌러 작동음과 전개 방향이 바뀌는지 확인합니다.
- T/G 및 Q/E로 꼬리날개를 확인합니다. 출력 증가 시 프로펠러 잔상, 1인칭 계기판 바늘과 옆창, 속도에 따른 바람 소리를 확인합니다. P를 여러 번 누르고 도시로 복귀한 뒤 카메라의 근거리 물체가 잘리지 않는지 확인합니다.
- Alt, Shift, Alt+Tab, 캡처 후 비행 세션이 유지되는지 확인합니다. Esc 한 번은 안내만 표시하고 1초가 지나면 사라집니다. 두 번째 입력이 1초 이내면 종료합니다.

### 전체 비행 흐름

1. 개발용 플레이셋에서 Runway Skylines 로컬 빌드만 사용합니다. 중복된 구버전은 비활성화합니다. 저장본 복사본으로 진입하세요.
2. 평탄한 공터 근처로 줌인하고 왼쪽 상단 비행기 버튼을 누릅니다. 모형과 노란 450m 안내선이 지면 커서를 따라가는지 확인합니다. Q/E 한 번마다 45°, 길게 누르면 반복 회전하며, Shift+휠 한 칸마다 2.5°씩 회전하고 일반 휠로는 기체가 회전하지 않으면서 도시 카메라가 확대·축소되어야 합니다. 좌클릭 전에는 이륙 버튼이 없어야 합니다.
3. 좌클릭 확정 후 마우스를 움직여도 기체가 고정되는지, 다시 배치 후 이륙을 누르면 같은 위치와 방위에서 1인칭으로 시작하는지 확인합니다.
4. HUD 비행 정보가 좌측 상단에 정렬되는지, W를 누를 때 100%를 넘어가고 THR이 빨간색으로 표시되며 손을 떼면 100%까지 부드럽게 돌아오는지 확인합니다. 마우스 목표 추적, Q/E·T/G·A/D, 플랩 F, 기어 L, 3인칭 전환 P 및 휠 확대·축소, 비행 중 고해상도 기체 모형 표시, 좌클릭 발사, 우클릭 유지 중 조작 잠금과 시야 복원을 점검합니다. 비행 중 도시 명령이 실행되지 않아야 합니다.
5. 바퀴를 펴서 완만히 착륙한 뒤 S로 멈춥니다. 실패 시 복귀, 배치 취소, 1초 이내 Esc 두 번, 저장본 재로드, 모드 종료 후 카메라와 커서 및 도시 입력 복구를 확인합니다. 반복 실행 시 기체나 안내선이 남지 않아야 합니다.
6. 비행 시작 후 엔진음이 들리는지, W/S로 저·중·고출력이 부드럽게 전환되는지 확인합니다. 정지/공중에서는 활주음이 없어야 하고, 지상 활주에서만 들리며, 정상 접지 순간 착지 효과는 한 번만 재생되어야 합니다. Esc 두 번 종료 및 반복 진입 시 소리가 남지 않아야 합니다. 격발음은 변경하지 않았습니다.
7. 오류가 나면 게임을 종료하고 다음 로그를 확인합니다.

```powershell
$log = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\RunwaySkylines.Mod.log'
Get-Content -LiteralPath $log -Tail 100
```

로그의 예상 항목: `Runway Skylines loaded. M1 flight prototype.`, `Runway Skylines UI bindings registered.`, `Runway Skylines menu opened.`, `Runway Skylines menu closed.`.

### 고도 콜아웃 및 경고 나레이션

- 설정 → Mods → Runway Skylines → 사운드에 나레이션 및 경고음 볼륨(0–100%)이 추가됩니다. 기존 비행 사운드 볼륨은 독립적입니다. 두 슬라이더를 각각 0%, 50%, 100%로 바꿔 확인하세요.
- 이륙 직후·상승·기어를 접은 저공비행·큰 뱅크에서는 콜아웃이 나지 않아야 합니다. 공중에서 충분히 상승한 뒤 기어를 펼치고 평지로 완만하게 접근하면 지면 기준 50/40/30/20/10ft에서 해당 남성 음성이 한 번씩 나옵니다. 실제 게임 경과에 맞춰 음성이 재생되며 프레임 사이 여러 고도를 지나면 가장 최근 값만 사용합니다.
- 게임 내 급한 하강이 지속되면 Sink rate, 이후 경고가 지속되면 Pull up, 지형이 예상 이동 공간을 침범하면 Terrain, terrain 후 Pull up, 게임 비행 모델의 받음각이 실속 한계 가까이에 유지되면 Stall이 나옵니다. 정상 착륙과 일반 선회에서는 경고가 불필요하게 나오지 않아야 합니다.
- TerrainSystem 지면 높이 기반으로 언덕과 산은 확인하지만 개별 건물·교량·가로등의 충돌체는 현재 탐지하지 않습니다. 이는 게임 연출이며 실제 항공기의 GPWS/실속 경고 기준을 구현한 것이 아닙니다.
- 경고가 유지되는 동안 숫자 콜아웃은 우선순위에서 밀리고, 상황 해소·접지·종료 시 경고가 남지 않아야 합니다. 로그에서 `Runway Skylines altitude callouts and warning audio ready.` 및 `Runway Skylines callout:`을 확인하세요.

### 넓은 선회 추가 보조

- 작은 마우스 입력과 방향 전환 감각은 기존대로 유지합니다. 큰 뱅크의 게임 수평 이동 방향만 부드럽게 최대 20% 보조하며, 실속 중에는 이 보조가 적용되지 않습니다. 기존 선회 테스트와 별도로 큰 좌우 선회가 조금 더 빠른지 확인하세요.
- 밤의 그림자는 게임 조명 조건에 따릅니다. 1.7.0f1 패치에서는 달이 지평선 아래에 있으면 달빛 그림자 렌더링을 생략합니다. 주간 그림자가 정상인 경우 강제로 가로등 조명 설정을 변경하지 않습니다.

### 교량·고가도로 이착륙

- 배치 상태에서 넓고 평탄한 교량 상판을 가리키면 기체가 지형 아래가 아닌 상판에 놓여야 합니다. 경사진 시점에서도 가장 먼저 보이는 도로 상판을 선택하는지 확인하세요.
- 충분히 긴 교량 또는 고가도로에서 이륙하고, 같은 상판 위에 정상적으로 착륙·활주하세요. 교량 아래 지상에서도 기체가 위 도로로 순간 이동하지 않아야 합니다.
- 두 교량이 겹칠 때는 기체보다 아래에 있는 가장 가까운 상판이 접지 기준입니다. 상판 끝을 벗어나면 지면으로 순간 이동하지 않고 다시 공중 상태가 됩니다.
- 일반 도로 네트워크의 EdgeGeometry 상판 경계 곡선을 근사하여 접지합니다. 특수 건물 지붕, 철도, 교각·난간과 같은 장식/장애물의 충돌은 지원하지 않습니다. 복잡한 교차로와 상판 이음부는 실게임 검증이 필요합니다.
- 착륙 콜아웃과 HUD의 AGL은 기체 아래 도로 상판이 있을 때 그 높이를 기준으로 합니다. 기존 Terrain 경고는 지형 기반으로 유지합니다.
