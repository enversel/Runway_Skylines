# Runway Skylines — Flight Audio v2

## 버전 2 (2026-12-23)

라이선스가 불명확한 기존 10초 영상의 음원을 사용하지 않고, CC0 1.0을 명시한 현장 녹음을 새로 편집했습니다. 아래는 게임용 음향 디자인이며 Mk Ia의 정확한 기체·출력별 실측 녹음이나 실제 콕핏 음향을 재현했다는 주장은 아닙니다.

| 파일명 (확장자 제외) | 길이 | 용도 |
| --- | ---: | --- |
| spitfire_engine_start | 4.85s | 엔진 등장 원샷 |
| spitfire_engine_low_loop | 14.97s | 아이들 / 저출력 |
| spitfire_engine_mid_loop | 15.78s | 중출력 |
| spitfire_engine_high_loop | 27.47s | 고출력 |
| spitfire_gear_roll_loop | 23.20s | 지상 활주 마찰음 |
| spitfire_gear_touchdown | 2.40s | 지면 접촉 효과음 |

WAV: 48 kHz stereo PCM16. OGG: 48 kHz stereo Vorbis q6. 게임에 OGG를 쓰고 WAV는 마스터로 보관할 수 있습니다. 이름은 기존 대응 파일과 동일합니다.

엔진은 서로 다른 실제 녹음 구간을 사용해 루프 안에 짧은 조각을 복제하지 않았습니다. 저역/바람 필터링, 부드러운 음량 보정, 원형 크로스페이드, 루프 경계 샘플 정렬을 적용했습니다. 세 엔진 루프의 디코딩 후 RMS는 약 −21.8/−16.2/−14.2 dBFS입니다. 출력에 따라 레이어를 부드럽게 전환하는 것을 권장합니다. 두 층이 동시에 최대 볼륨으로 더해지지 않도록 합니다.

시동 음원은 공개 영상의 엔진음 등장 부분을 게임용으로 다듬은 것이며, 독립적으로 녹음된 점화/시동 효과가 아닙니다. 접지음은 글라이더, 활주 마찰음은 자동차 타이어의 현장 녹음으로 만든 연출용 효과입니다. 기존 총성 파일은 변경하거나 이 팩에 포함하지 않았습니다.

## Source credits / rights

All source recordings used below were individually marked CC0 1.0 by their uploaders on their source pages. CC0 permits copying, adaptation and redistribution, including commercial use. Source credit is retained here for traceability. No War Thunder asset, unlicensed YouTube download, or old uncertain-license source is included. No isolated real Spitfire Mk Ia power-stage samples are claimed.

- **John Veit (Wikimedia user 5shot)** — [Hawker Hurricane and Supermarine Spitfire start-up and fly-by at Paine Field USA Aug 2010 with sound](https://commons.wikimedia.org/wiki/File:Hawker_Hurricane_and_Supermarine_Spitfire_start-up_and_fly-by_at_Paine_Field_USA_Aug_2010_with_sound.ogv), CC0 1.0. Original SHA-1: `74e3e6246eadade002e769a94b5028ab5668f691`. Low 3.0–12.4s and 14.0–22.5s; mid 14.0–22.5s (repitched); high 24.4–43.9s.
- **John Veit (Wikimedia user 5shot)** — [Supermarine Spitfire and Curtiss P-40C Tomahawk start-up and fly-by at Paine Field USA May 2010 with sound](https://commons.wikimedia.org/wiki/File:Supermarine_Spitfire_and_Curtiss_P-40C_Tomahawk_start-up_and_fly-by_at_Paine_Field_USA_May_2010_with_sound.ogv), CC0 1.0. Original SHA-1: `aaca11a3d2a6fcfa05f7c3c4d758fbd851110e24`. Start 8.35–13.2s; mid 24.6–35.7s; high 64.5–77.6s.
- **orlandorizo** — [Car rolling on asphalt](https://freesound.org/people/orlandorizo/sounds/591079/), CC0 1.0. Public high-quality MP3 preview, selected 13.5–38.5s, used as ground-roll Foley.
- **Grotelue** — [Sailplane Landing](https://freesound.org/people/Grotelue/sounds/204737/), CC0 1.0. Public high-quality MP3 preview, selected 1.65–4.05s, used as touchdown Foley.
- License: https://creativecommons.org/publicdomain/zero/1.0/

Changes: audio extraction, edits, gain, EQ, stereo width, crossfades, some creative repitching, and loop processing. Archive contains processed audio only, not the source videos.

## QA

`quality_check.json` records decoded OGG sample counts, RMS, peak and boundary discontinuities. WAV and decoded OGG durations match exactly. All loop boundary jumps <0.008 of full scale; no decoded clipping. Auditory subjective in-game review remains necessary; numerical continuity does not guarantee that every texture transition is inaudible.

Do not replace the original set until the new audio is approved.

## Game altitude / warning narration (2026-12-23)

Approved synthetic English game cues: male altitude callouts (FFmpeg libflite RMS),
female warnings (libflite SLT), with original electronic warning tones mixed into
the warnings. No aircraft recordings or other game's warning assets were copied.
Flite is from Carnegie Mellon University / the CMU voice projects
(https://github.com/festvox/flite); the engine and its models are not distributed
in this mod. OGG 48 kHz mono Vorbis q6; separate lossless voice/tone masters
retained outside the repo. Both terrain wording variants are retained;
`callout_terrain_terrain.ogg` is used in the game.

These are fictional game cues, not real aircraft alert equipment. No existing
engine/roll/touchdown audio was changed. The narration/alert gain is independent
of the flight-effects slider.

## RSM4 cockpit and actuator effects

These three original effects were generated with OpenAI Sound for this mod.
They are separate from the CC0 field recordings and the voice callouts above.
All are 48 kHz stereo Ogg Vorbis. The existing flight volume slider controls them.

- `spitfire_gear_actuator.ogg` plays for 4 seconds with a hydraulic whir and locking clunk.
- `spitfire_flaps_actuator.ogg` plays a 1.5 second pneumatic movement.
- `spitfire_wind_loop.ogg` loops 6.5 seconds of canopy airflow with a 0.5 second equal-power crossfade. The gain follows airspeed in the cockpit.
