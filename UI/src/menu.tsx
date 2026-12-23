import React from "react";
import { useValue } from "cs2/api";
import { FloatingButton } from "cs2/ui";
import {
  aimX$, aimY$, noseX$, noseY$, BailPhase, bailPhase$, closeMenu, instruments$, menuOpen$, notice$, place, reposition,
  cityUI$, hints$, feet$, exitPending$, bank$, toggleCityUI, toggleHints, useFeetUnit, useMeterUnit,
  Stage, stage$, startFlight, toggleMenu, tracers$, flightHint$, rotationKeys$, takeoffHint$
} from "./bindings";
import { BailoutHud } from "./bailout";
import { toolbarIcon } from "./toolbar-icon";
import styles from "./menu.module.css";

export function RunwayLauncher() {
  const open = useValue(menuOpen$);
  return <FloatingButton src={toolbarIcon} style={{ flexShrink: 0 }}
    selected={open} onSelect={toggleMenu} tooltipLabel="Runway Skylines" />;
}

// The HUD uses the game's compact monospaced typeface, which lacks some Unicode
// glyphs. Translate display-only categorical values into ASCII avionics labels
// while leaving the Korean menu and original telemetry binding unchanged.
const gearLabels: Record<string, string> = { "접힘": "UP", "전개": "DOWN", "작동": "MOVING" };
const viewLabels: Record<string, string> = { "1인칭": "1ST PERSON", "3인칭": "3RD PERSON" };
const modeLabels: Record<string, string> = { "둘러보기": "LOOK", "지상": "GROUND", "실속": "STALL", "비행": "FLIGHT" };

function displayLabel(labels: Record<string, string>, raw: string) {
  return Object.prototype.hasOwnProperty.call(labels, raw) ? labels[raw] : "--";
}

// Keep the existing game telemetry binding backward-compatible.
function flightReadout(instruments: string) {
  const parsed = /^(\S+)\s+(\S+)\s+(-?\d+)\s*km\/h\s+AGL\s+(-?\d+\s*(?:m|ft))\s+(WEP|출력)\s+(\d+)%\s+실속 기준\s+(\d+)\s*km\/h\s+플랩\s+(\S+)\s+기어\s+(\S+)\s+뱅크\s+(-?\d+)°/u.exec(instruments.trim());
  const rows = parsed ? [
    ["THR", parsed[6] + "%" + (parsed[5] === "WEP" ? " WEP" : "")],
    ["SPD", parsed[3] + " km/h"],
    ["AGL", parsed[4]],
    ["STALL", parsed[7] + " km/h"],
    ["FLAPS", displayLabel(gearLabels, parsed[8])],
    ["GEAR", displayLabel(gearLabels, parsed[9])],
    ["BANK", parsed[10] + " deg"],
    ["VIEW", displayLabel(viewLabels, parsed[1])],
    ["MODE", displayLabel(modeLabels, parsed[2])]
  ] : [];
  const wep = parsed != null && (parsed[5] === "WEP" || Number(parsed[6]) > 100);
  return (
    <div className={styles.readout} aria-label="Flight instruments">
      {rows.map(([label, value]) => (
        <div className={styles.instrumentRow} key={label}>
          <span className={styles.instrumentLabel}>{label}</span>
          <span data-telemetry={label} className={label === "THR" && wep ? styles.wep : undefined}>{value}</span>
        </div>
      ))}
    </div>
  );
}

// The Game slot is shared with the city interface. Scope hiding to its siblings.
// A stable ref removes the class on unmount, including a crash or city change.
let gameLayer: HTMLElement | null = null;
function isolateFlightHud(hud: HTMLDivElement | null) {
  gameLayer?.classList.remove(styles.hideCity);
  gameLayer = hud?.parentElement ?? null;
  gameLayer?.classList.add(styles.hideCity);
}

// Cohtml can lay out Korean text differently from desktop HTML; keep each
// short line within the card even if automatic wrapping is unavailable.
function panelLines(text: string) {
  const limit = 16;
  const width = (ch: string) => ch.charCodeAt(0) > 127 ? 1 : .65;
  const lines: string[] = [];
  let line = "", used = 0;
  for (const word of text.trim().split(/\s+/u)) {
    const wordWidth = Array.from(word).reduce((n, ch) => n + width(ch), 0);
    if (line && used + .65 + wordWidth > limit) {
      lines.push(line); line = ""; used = 0;
    }
    if (line) { line += " "; used += .65; }
    for (const ch of Array.from(word)) {
      if (line && used + width(ch) > limit) {
        lines.push(line); line = ""; used = 0;
      }
      line += ch; used += width(ch);
    }
  }
  if (line) lines.push(line);
  return lines.map((part, index) => <span className={styles.introLine} key={index}>{part}</span>);
}

export function RunwayMenu() {
  const open = useValue(menuOpen$);
  const stage = useValue(stage$);
  const instruments = useValue(instruments$);
  const notice = useValue(notice$);
  const x = useValue(aimX$), y = useValue(aimY$);
  const nx = useValue(noseX$), ny = useValue(noseY$);
  const seated = useValue(bailPhase$) === BailPhase.Seated;
  const cityUI = useValue(cityUI$), hints = useValue(hints$), feet = useValue(feet$);
  const bank = useValue(bank$), exitPending = useValue(exitPending$);
  const exitPrompt = exitPending && <div className={styles.exitPrompt}>종료하려면 Esc를 한 번 더 누르세요</div>;
  const tracers = useValue(tracers$);
  const flightHint = useValue(flightHint$), rotationKeys = useValue(rotationKeys$), takeoffHint = useValue(takeoffHint$);
  if (stage === Stage.Flying) {
    return (
      <div ref={cityUI ? undefined : isolateFlightHud} className={styles.overlay + " " + styles.flightHud} onContextMenu={e => e.preventDefault()}>
        {exitPrompt}
        <BailoutHud />
        {seated && <>
        {flightReadout(instruments)}
        <div aria-label="Artificial horizon" className={styles.horizon}
          style={{ transform: "translate(-50%, -50%) rotate(" + (-bank) + "deg)" }}>
          <div className={styles.wing} /><div className={styles.wing} />
        </div>
        <div className={styles.centerDot} aria-label="Viewport center" />
        {nx >= 0 && nx <= 1 && ny >= 0 && ny <= 1 &&
          <div className={styles.sight} aria-label="Aircraft forward direction"
            style={{ left: (nx * 100) + "%", top: (ny * 100) + "%" }}>+</div>}
        <div className={styles.aim} style={{ left: (50 + x * 22) + "%", top: (50 - y * 30) + "%" }} />
        {tracers && tracers.split(" ").map((point, index) => {
          const [u, v] = point.split(",").map(Number);
          return <div key={index} className={styles.tracer} style={{ left: u / 10 + "%", top: v / 10 + "%" }} />;
        })}
        {hints && <div className={styles.keys}>{flightHint}</div>}
        </>}
      </div>
    );
  }
  if (!open) return null;
  return (
    <div className={styles.overlay}>
      {stage === Stage.Preview && <div className={styles.map} onMouseDown={e => {
        if (e.button === 0) place();
      }} />}
      {exitPrompt}
      <section className={styles.panel} aria-label="Runway Skylines">
        <header className={styles.header}>
          <div>
            <div className={styles.kicker}>RUNWAY / SKYLINES</div>
            <h2 className={styles.title}>Spitfire Mk Ia</h2>
          </div>
          <button className={styles.close} onClick={closeMenu} aria-label="닫기 / Close">×</button>
        </header>
        {notice && <div className={styles.notice}>{panelLines(notice)}</div>}
        {stage === Stage.Preview && <div className={styles.card}>
          <div className={styles.cardTitle}>이륙 지점 선택</div>
          <p className={styles.intro}>{panelLines("평탄한 지면에 기체를 놓으세요. " + rotationKeys + "로 45°, Shift+휠로 2.5°씩 회전하고 좌클릭으로 확정합니다.")}</p>
          <div className={styles.badge}>노란 경로 450 m · 장애물은 직접 확인하세요</div>
        </div>}
        {stage === Stage.Placed && <div className={styles.card}>
          <div className={styles.cardTitle}>이륙 준비 완료</div>
          <p className={styles.intro}>{panelLines(takeoffHint)}</p>
          <button className={styles.launch} onClick={startFlight}>이륙 / Take off</button>
          <button className={styles.back} onClick={reposition}>다시 배치</button>
        </div>}
        {(stage === Stage.Preview || stage === Stage.Placed) && <div className={styles.options}>
          <div className={styles.kicker}>비행 화면</div>
          <button className={styles.option} role="checkbox" aria-checked={cityUI} onClick={toggleCityUI}>
            CS2 기본 UI <span className={styles.check}>{cityUI ? "✓" : ""}</span>
          </button>
          <button className={styles.option} role="checkbox" aria-checked={hints} onClick={toggleHints}>
            조작법 표시 <span className={styles.check}>{hints ? "✓" : ""}</span>
          </button>
          <div className={styles.option} role="radiogroup" aria-label="HUD 고도 단위">
            HUD 고도 단위
            <div className={styles.units}>
              <button role="radio" aria-checked={!feet} onClick={useMeterUnit}>m</button>
              <button role="radio" aria-checked={feet} onClick={useFeetUnit}>ft</button>
            </div>
          </div>
        </div>}
        {instruments && <div className={styles.notice}>{instruments}</div>}
        <button className={styles.back} onClick={closeMenu}>도시로 돌아가기 / Back to city</button>
      </section>
    </div>
  );
}
