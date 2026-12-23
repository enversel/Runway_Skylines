# Paradox Mods 첫 게시 (Windows PC)

Runway Skylines의 기체·조종사·낙하산·음성·현지화는 DLL 내장 리소스입니다. 별도의 에셋 모드나 의존성을 추가하지 않고 코드 모드 하나로 게시합니다.

## 1. 릴리스 빌드 및 최종 실게임 검증

게임을 완전히 종료하고 저장소 루트에서 각 명령을 순서대로 실행합니다. 오류가 발생하면 다음 단계로 넘어가지 않습니다.

```powershell
cd C:\CS2Modding\Runway_Skylines
git pull --ff-only origin main
git rev-parse --short HEAD
dotnet run --project .\Tests\FlightTests.csproj -c Release
node Tests/verify_settings_localization.cjs
dotnet build .\RunwaySkylines.csproj -c Release --no-incremental
cd UI
$modsPath = $env:CSII_LOCALMODSPATH
if (-not $modsPath) { $modsPath = [Environment]::GetEnvironmentVariable('CSII_LOCALMODSPATH', 'User') }
$env:RUNWAY_SKYLINES_UI_OUTPUT = Join-Path $modsPath 'RunwaySkylines'
npm.cmd test
npm.cmd run build
cd ..
Get-ChildItem -LiteralPath $env:RUNWAY_SKYLINES_UI_OUTPUT
```

처음 작업하는 PC라면 UI 폴더에서 `npm.cmd ci --ignore-scripts`를 먼저 실행합니다. DLL과 동일한 폴더에 `RunwaySkylines.mjs` 및 `RunwaySkylines.css`가 있는지 확인합니다. C#을 나중에 다시 빌드하는 경우 UI도 다시 빌드해야 합니다.

실게임에서 옵션 → Runway Skylines → 키보드/컨트롤러 탭의 피치 반전을 각각 확인합니다. 기본값은 모두 꺼짐이며, 다른 장치나 롤/요/마우스 입력에는 영향을 주지 않아야 합니다. 초기화 후 기본값 복원, 재시작 후 저장값, 언어 및 UI 확인을 마칩니다.

## 2. 첫 게시 준비

- 대표 이미지(권장: 1024×1024 PNG)를 `Properties/Thumbnail.png`에 저장합니다.
- `Properties/PublishConfiguration.xml`의 `<Publish>` 아래에 `<Thumbnail Value="Properties/Thumbnail.png" />`을 추가합니다. 경로가 인식되지 않으면 PC의 절대 경로로 지정합니다. 최초 게시 전 `ModId`는 빈 값으로 둡니다.
- 게시 설정에는 0.1.0, 게임 1.7.0f1, Code Mod 분류, 한국어/영어 README와 동일한 설명 및 AI 사용 공개 문구가 있습니다.
- 게임에서 Paradox 계정 로그인과 모딩 도구 설치 상태를 확인합니다. 썸네일은 필수입니다([공식 패치 노트](https://www.paradoxinteractive.com/games/cities-skylines-ii/news/patch-notes-spring-cleaning)).
- 파일과 라이선스/크레딧을 검토한 뒤, 게시할 준비가 되면 게임을 완전히 종료합니다.

## 3. 게시

아래 명령은 실제 첫 게시를 수행합니다. 준비가 끝난 뒤에만 실행하세요. 저장소 루트에서 실행하고 `$content`는 1단계와 동일한 DLL/UI가 있는 폴더여야 합니다.

```powershell
$publisher = [Environment]::GetEnvironmentVariable('CSII_MODPUBLISHERPATH','User')
if (-not $publisher) { $publisher = $env:CSII_MODPUBLISHERPATH }
$content = $env:RUNWAY_SKYLINES_UI_OUTPUT
& $publisher Publish (Resolve-Path .\Properties\PublishConfiguration.xml).Path -c $content -v
```

매번 실행하는 `dotnet publish`는 SDK가 모드 폴더를 재구성하면서 JS/CSS를 지울 수 있으므로 위 직접 게시 명령을 사용합니다. 로그인 정보는 명령에 직접 넣지 않습니다.

성공 후 Paradox Mods의 내 모드에서 새 ModId, 썸네일, 설명, 버전, 공개 상태를 확인합니다. 처음 숨김 상태로 등록되면 검토 후 공개합니다. 다음 버전부터는 발급받은 ModId로 기존 항목의 새 버전(`NewVersion`)을 게시합니다. 최초 게시 명령을 반복해 중복 항목을 만들지 않습니다. 새 플레이셋에서 로컬 모드를 비활성화하고 배포본 하나만 구독하여 실행을 확인합니다.
