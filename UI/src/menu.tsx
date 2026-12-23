import React from "react";
import { useValue } from "cs2/api";
import { FloatingButton } from "cs2/ui";
import {
  aimX$, aimY$, closeMenu, instruments$, menuOpen$, notice$, place, reposition,
  Stage, stage$, startFlight, toggleMenu, tracers$, flightHint$, rotationKeys$, takeoffHint$
} from "./bindings";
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
const gearLabels: Record<string, string> = { "접힘": "UP", "전개": "DOWN" };
const viewLabels: Record<string, string> = { "1인칭": "1ST PERSON", "3인칭": "3RD PERSON" };
const modeLabels: Record<string, string> = { "둘러보기": "LOOK", "지상": "GROUND", "실속": "STALL", "비행": "FLIGHT" };

function displayLabel(labels: Record<string, string>, raw: string) {
  return Object.prototype.hasOwnProperty.call(labels, raw) ? labels[raw] : "--";
}

// Keep the existing game telemetry binding backward-compatible.
function flightReadout(instruments: string) {
  const parsed = /^(\S+)\s+(\S+)\s+(-?\d+)\s*km\/h\s+AGL\s+(-?\d+)\s*m\s+(WEP|출력)\s+(\d+)%\s+실속 기준\s+(\d+)\s*km\/h\s+플랩\s+(\S+)\s+기어\s+(\S+)\s+뱅크\s+(-?\d+)°/u.exec(instruments.trim());
  const rows = parsed ? [
    ["THR", parsed[6] + "%" + (parsed[5] === "WEP" ? " WEP" : "")],
    ["SPD", parsed[3] + " km/h"],
    ["AGL", parsed[4] + " m"],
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

export function RunwayMenu() {
  const open = useValue(menuOpen$);
  const stage = useValue(stage$);
  const instruments = useValue(instruments$);
  const notice = useValue(notice$);
  const x = useValue(aimX$), y = useValue(aimY$);
  const tracers = useValue(tracers$);
  const flightHint = useValue(flightHint$), rotationKeys = useValue(rotationKeys$), takeoffHint = useValue(takeoffHint$);
  if (stage === Stage.Flying) {
    return (
      <div className={styles.overlay} onContextMenu={e => e.preventDefault()}>
        {flightReadout(instruments)}
        <div className={styles.sight}>+</div>
        <div className={styles.aim} style={{ left: (50 + x * 22) + "%", top: (50 - y * 30) + "%" }} />
        {tracers && tracers.split(" ").map((point, index) => {
          const [u, v] = point.split(",").map(Number);
          return <div key={index} className={styles.tracer} style={{ left: u / 10 + "%", top: v / 10 + "%" }} />;
        })}
        <div className={styles.keys}>
          {flightHint}
        </div>
      </div>
    );
  }
  if (!open) return null;
  return (
    <div className={styles.overlay}>
      {stage === Stage.Preview && <div className={styles.map} onMouseDown={e => {
        if (e.button === 0) place();
      }} />}
      <section className={styles.panel} aria-label="Runway Skylines">
        <header className={styles.header}>
          <div>
            <div className={styles.kicker}>RUNWAY / SKYLINES</div>
            <h2 className={styles.title}>Spitfire Mk Ia</h2>
          </div>
          <button className={styles.close} onClick={closeMenu} aria-label="닫기 / Close">×</button>
        </header>
        {notice && <div className={styles.notice}>{notice}</div>}
        {stage === Stage.Preview && <div className={styles.card}>
          <div className={styles.cardTitle}>이륙 지점 선택</div>
          <p className={styles.intro}>평탄한 지면에 기체를 놓으세요. {rotationKeys}로 45°, Shift+휠로 2.5°씩 회전하고 좌클릭으로 확정합니다.</p>
          <div className={styles.badge}>노란 경로 450 m · 장애물은 직접 확인하세요</div>
        </div>}
        {stage === Stage.Placed && <div className={styles.card}>
          <div className={styles.cardTitle}>이륙 준비 완료</div>
          <p className={styles.intro}>{takeoffHint}</p>
          <button className={styles.launch} onClick={startFlight}>이륙 / Take off</button>
          <button className={styles.back} onClick={reposition}>다시 배치</button>
        </div>}
        {instruments && <div className={styles.notice}>{instruments}</div>}
        <button className={styles.back} onClick={closeMenu}>도시로 돌아가기 / Back to city</button>
      </section>
    </div>
  );
}
