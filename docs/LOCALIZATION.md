# Runway Skylines 현지화 방향성

Metro Studio의 [현지화 규칙](https://github.com/enversel/Metro-Studio/blob/main/docs/LOCALIZATION.md)을 이어받되, 도시 항공 자유비행 모드에 맞춰 항공 용어와 간결한 게임 UI 표현을 우선한다.

## 1. 지원 언어와 전환 방식

총 **10개 언어**를 지원한다. 한국어를 보존하고 영어를 공통 대체 언어로 사용한다.

| 게임 로케일 ID | 표시 언어 | 번역 기준 |
|---|---|---|
| ko-KR | 한국어 | 기존 사용자 검증 문구 유지 |
| en-US | English | 미국 영어, 항공 UI 기본 용어 |
| de-DE | Deutsch | 독일어 |
| es-ES | Español | 스페인 스페인어 |
| fr-FR | Français | 프랑스 프랑스어 |
| ja-JP | 日本語 | 일본어 |
| pl-PL | Polski | 폴란드어 |
| pt-BR | Português (Brasil) | 브라질 포르투갈어 |
| ru-RU | Русский | 러시아어 |
| zh-HANS | 简体中文 | 중국 본토 간체 중국어 |

- CS2 본편의 언어 선택을 따르며 별도의 모드 언어 선택기는 만들지 않는다.
- `zh-CN`은 `zh-HANS`, `ko`는 `ko-KR`과 같은 번역으로 처리한다. 번체자나 다른 포르투갈어 로케일을 임의로 간체/브라질어로 간주하지 않는다.
- 지원하지 않는 언어 또는 누락된 번역 키는 영어로 대체한다.
- 게임 이름 Runway Skylines, 기체 명칭 Spitfire Mk Ia 등 브랜드와 고유명사는 원문 표기를 유지한다.

## 2. 번역 대상 및 고정 표기

| 대상 | 처리 |
|---|---|
| 배치 카드, 설명, 고도 단위 옵션, 버튼, 툴팁 | 선택한 게임 언어 |
| 비행 시작/복귀 안내, 조작 안내, 오류/착륙 실패 문구 | 선택한 게임 언어 |
| 탈출 확인 진행률, 자유낙하·낙하산 상태, 착지 복귀 안내 | 선택한 게임 언어 |
| 실제 게임 설정의 그룹·키 재할당·슬라이더·설명 | 선택한 게임 언어 |
| 접근성 라벨 | 선택한 게임 언어 |
| 좌측 상단 계기 HUD(THR, SPD, AGL, STALL, FLAPS, GEAR, BANK, VIEW, MODE, WEP, UP/DOWN/MOVING 등) | 기존 영문 ASCII 고정 |
| 콕핏 계기판 텍스처, 영문 음성 콜아웃/경고음 | 기존 원본 유지 |
| 로그, 내부 키, 모드 API, 자산 ID, 저장된 설정 | 번역하지 않음 |

HUD의 고정 영문은 이전에 일부 글꼴에서 한글·도 기호가 네모로 깨진 문제를 방지하는 의도적인 예외다. 플랩/기어 상태, 단위, 숫자와 WEP 빨간색은 이미 실게임 검증을 통과한 형식을 바꾸지 않는다. 사용자 승인 음성은 언어와 무관하게 50/40/30/20/10 ft, Sink rate, Terrain, Pull up, Stall 그대로 재생한다. 새 음성 합성이나 다른 언어 음원은 이번 범위가 아니다.

## 3. 용어의 의미와 번역 제안

다음은 번역 문맥을 통일하기 위한 용어집이다. 실제 CS2 번역 파일이나 지역별 공식 항공 문헌과 일치한다고 주장하지 않는다. 출시 전에 원어민 또는 해당 언어로 게임을 실행해 교정할 수 있다.

| 개념 | ko-KR | en-US | de-DE | es-ES | fr-FR | ja-JP |
|---|---|---|---|---|---|---|
| 이륙 | 이륙 | Takeoff | Start | Despegue | Décollage | 離陸 |
| 착륙 | 착륙 | Landing | Landung | Aterrizaje | Atterrissage | 着陸 |
| 출력 | 출력 | Power | Leistung | Potencia | Puissance | 出力 |
| 실속 | 실속 | Stall | Strömungsabriss | Pérdida | Décrochage | 失速 |
| 플랩 | 플랩 | Flaps | Landeklappen | Flaps | Volets | フラップ |
| 랜딩기어 | 랜딩기어 | Landing gear | Fahrwerk | Tren de aterrizaje | Train d'atterrissage | 降着装置 |
| 피치 | 피치 | Pitch | Nicken | Cabeceo | Tangage | ピッチ |
| 요 | 요 | Yaw | Gieren | Guiñada | Lacet | ヨー |
| 롤 | 롤 | Roll | Rollen | Alabeo | Roulis | ロール |
| 지면 기준 고도 | 지면 기준 고도 | Above ground level | Höhe über Grund | Altura sobre el terreno | Hauteur au-dessus du sol | 対地高度 |
| 자유낙하 | 자유낙하 | Freefall | Freier Fall | Caída libre | Chute libre | 自由落下 |
| 낙하산 | 낙하산 | Parachute | Fallschirm | Paracaídas | Parachute | パラシュート |

| 개념 | pl-PL | pt-BR | ru-RU | zh-HANS |
|---|---|---|---|---|
| 이륙 | Start | Decolagem | Взлёт | 起飞 |
| 착륙 | Lądowanie | Pouso | Посадка | 着陆 |
| 출력 | Moc | Potência | Мощность | 功率 |
| 실속 | Przeciągnięcie | Estol | Сваливание | 失速 |
| 플랩 | Klapy | Flapes | Закрылки | 襟翼 |
| 랜딩기어 | Podwozie | Trem de pouso | Шасси | 起落架 |
| 피치 | Pochylenie | Arfagem | Тангаж | 俯仰 |
| 요 | Odchylenie | Guinada | Рыскание | 偏航 |
| 롤 | Przechylenie | Rolagem | Крен | 横滚 |
| 지면 기준 고도 | Wysokość nad terenem | Altura acima do solo | Высота над землёй | 离地高度 |
| 자유낙하 | Swobodny spadek | Queda livre | Свободное падение | 自由落体 |
| 낙하산 | Spadochron | Paraquedas | Парашют | 降落伞 |

### 표현 기준

- '출력'은 엔진의 게임 내 출력 조작이다. 속도 또는 실제 추력의 단위로 번역하지 않는다.
- '실속 기준 속도'는 HUD가 계산하는 게임 상태값이다. 엔진 정지나 제동으로 번역하지 않는다.
- '기어'는 변속기가 아닌 착륙장치(landing gear)다.
- '둘러보기'는 C를 누르는 동안의 비행 카메라 자유시점이다. 낙하 중에는 C 없이 자유시점이 작동하므로 안내 문구에서 C를 제거한 상태를 유지한다.
- '탈출'은 J를 3초 유지하는 게임 기능이며, 자유낙하·자동 낙하산 전개·착지 후 도시 복귀의 상태를 구분한다.
- 독일어 합성어와 러시아어·폴란드어 긴 문장은 짧은 기능 중심 표현을 택한다. 일본어·중국어는 현지 문자와 어순을 쓴다. 스페인어와 포르투갈어는 서로의 용어를 복사해 사용하지 않는다.
- 설명과 버튼은 친숙하고 명확하게 쓴다. 한국어는 사용자가 승인한 기존 말투 및 용어(예: 조작법 표시, 다시 배치, 랜딩기어 전환)를 최대한 보존한다.

## 4. 동적 문구·수치·레이아웃

- 키 변경을 지원하는 조작은 실제 바인딩에서 키 이름을 얻어 번역 문장의 자리표시자에 넣는다. W/S, Q/E 등을 번역 파일에 기본값으로 고정하지 않는다.
- 고정 조작 C/J/Esc/Shift/마우스와 낙하 WASD/P 안내는 그대로 의미를 유지한다. 컨트롤러 스틱과 고정 버튼 안내, 장치별 피치 반전 설명 및 이륙 안내에도 동일한 원칙을 적용한다. 실제 기능을 바꾸지 않는다.
- 문장은 통째로 번역하고 자리표시자 삽입 순서를 언어별로 바꿀 수 있게 한다. 내부 ID·단위 코드·바인딩 값과 표시용 문장을 분리한다.
- 고도 m/ft와 km/h의 의미와 단위 선택을 유지한다. 화면에 표시하는 소수점은 가능한 범위에서 로케일을 따르되 계기 HUD의 ASCII 숫자는 고정한다.
- 한글/중국어/일본어뿐 아니라 긴 유럽 언어 설명에서도 카드가 잘리지 않도록 줄바꿈을 검증한다. 하단 조작 안내와 탈출 진행 안내에서 화면 폭 초과를 방지한다.
- 새로운 텍스트는 10개 파일에 같은 키와 자리표시자 집합을 추가하고 영어 대체값을 갖게 한다. 미번역을 임의로 완료 표시하지 않는다.

## 5. 번역 파일과 개발 방법

- `Lang/UI/<locale>.json`: 인게임 사용자 인터페이스 및 안내.
- `Lang/Settings/<locale>.json`: CS2 모드 설정 및 키 할당.
- 파일은 UTF-8의 평면 JSON 문자열 사전이며 빌드 시 DLL에 내장된다. 개별 파일을 Mods 폴더에 복사할 필요가 없다.
- `SettingsLocale.cs`에서 게임 로케일에 맞춰 사전을 등록하며, UI는 `RunwaySkylines.` 접두사를 가진 키로 CS2의 현지화 API를 호출한다. 영어 UI 기본값은 UI 번들에도 포함한다.
- 네이티브 옵션 문자열은 기존 CS2 옵션 ID와 키바인딩 ID를 사용한다. 이 ID를 번역 키의 표시 문자열과 혼동하지 않는다.
- 문자열 변경 후 C#과 UI를 모두 다시 빌드한다. 번역을 추가할 때도 비행 로직 자체는 변경하지 않는다.

## 6. 검증 절차

1. `node Tests/verify_settings_localization.cjs`로 네이티브 설정 카탈로그 검사. `--mock` 옵션은 .NET 8 SDK로 실제 등록 코드를 모의 게임 API에서 실행한다. 누락된 키, 빈 문구, 잘못된 로케일 이름 또는 지원 외 언어의 영어 대체 동작을 확인한다.
2. `npm --prefix UI test`의 UI 카탈로그 및 모의 게임 바인딩 테스트로 10개 언어의 배치, 확정, 비행 안내, 탈출 확인, 낙하산 상태와 복귀 버튼을 확인한다. 기본 UI 숨김과 계기값 등 기존 회귀 테스트도 실행한다.
3. 전체 CS2 SDK 빌드 후 UI를 다시 빌드한다. DLL과 UI가 최신인지 확인한다.
4. 실제 게임의 언어를 한국어/영어/독일어/일본어/간체 중국어 등으로 바꾸어 모드 설정, 배치 단계, 키 재할당, HUD 안내, 낙하 화면과 경고 문구를 확인한다. 언어 전환 시 재시작이 필요하면 게임 안내를 따른다. 나머지 언어도 출시 전에 확인한다.
5. 한국어와 기존 영문 HUD, 음성, 입력·저장본이 이전과 동일한지 확인한다. 자동 검사 통과를 실제 게임 폰트·줄바꿈·카탈로그 등록 확인으로 간주하지 않는다.
