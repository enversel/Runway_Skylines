import React from "react";
import { useValue } from "cs2/api";
import { FloatingButton } from "cs2/ui";
import {
  aimX$, aimY$, noseX$, noseY$, BailPhase, bailPhase$, closeMenu, instruments$, menuOpen$, notice$, place, reposition,
  cityUI$, hints$, feet$, exitPending$, bank$, toggleCityUI, toggleHints, useFeetUnit, useMeterUnit,
  Stage, stage$, startFlight, toggleMenu, tracers$, flightHint$, rotationKeys$, takeoffHint$, gamepadActive$, padX$, padY$, padHint$
} from "./bindings";
import { BailoutHud } from "./bailout";
import { toolbarIcon } from "./toolbar-icon";
import styles from "./menu.module.css";
import { useText } from "./text";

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
function flightReadout(instruments: string, label: string) {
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
    <div className={styles.readout} aria-label={label}>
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
function panelLines(text: string, limit = 16, protect: string[] = []) {
  const width = (ch: string) => ch.charCodeAt(0) > 127 ? 1 : .65;
  const lines: string[] = [];
  const keyTokens = protect.filter(key => key && Array.from(key).reduce((n,ch)=>n+width(ch),0) <= limit)
    .sort((a,b) => b.length - a.length);
  let line = "", used = 0;
  for (const word of text.trim().split(/\s+/u)) {
    const wordWidth = Array.from(word).reduce((n, ch) => n + width(ch), 0);
    if (line && used + .65 + wordWidth > limit) {
      lines.push(line); line = ""; used = 0;
    }
    if (line) { line += " "; used += .65; }
    for (let index = 0; index < word.length;) {
      // CJK translations can attach a key label to adjacent text without
      // spaces. Avoid splitting a remapped shortcut across lines.
      const token = keyTokens.find(key => word.startsWith(key, index))
        ?? String.fromCodePoint(word.codePointAt(index)!);
      const tokenWidth = Array.from(token).reduce((n,ch)=>n+width(ch),0);
      if (line && used + tokenWidth > limit) {
        lines.push(line); line = ""; used = 0;
      }
      line += token; used += tokenWidth;
      index += token.length;
    }
  }
  if (line) lines.push(line);
  return lines.map((part, index) => <span className={styles.introLine} key={index}>{part}</span>);
}

// Keep the original single help line when it fits; longer languages wrap
// at separators rather than in the middle of key combinations.
function hintLines(text: string) {
  const width = (value: string) => Array.from(value).reduce((n, ch) =>
    n + (ch.charCodeAt(0) > 127 ? 1 : .65), 0);
  const lines: string[] = [];
  let line = "";
  for (const hint of text.split(" · ")) {
    const next = line ? line + " · " + hint : hint;
    if (line && width(next) > 95) { lines.push(line); line = hint; }
    else line = next;
  }
  if (line) lines.push(line);
  return lines.length === 1 ? lines[0] : lines.map((part, index) =>
    <span className={styles.hintLine} key={index}>{part}</span>);
}

// Translation occurs at the display boundary. The game may still publish the
// previous phase's telemetry for one frame; do not expose that internal payload.
function placementReadout(value: string, t: ReturnType<typeof useText>["t"]) {
  if (value === "placement.noPoint") return t("placement.noPoint");
  const match = /^placement\.point\|([0-9]{3})\|(-?\d+)$/.exec(value);
  return match ? t("placement.point", match[1], Number(match[2])) : "";
}

function hintArgs(value: string, fallback: string[]) {
  const parts = value.split("\n");
  return parts.length === fallback.length ? parts : fallback;
}

export function RunwayMenu() {
  const { t } = useText();
  const open = useValue(menuOpen$);
  const stage = useValue(stage$);
  const instruments = useValue(instruments$);
  const notice = useValue(notice$);
  const x = useValue(aimX$), y = useValue(aimY$);
  const nx = useValue(noseX$), ny = useValue(noseY$);
  const seated = useValue(bailPhase$) === BailPhase.Seated;
  const cityUI = useValue(cityUI$), hints = useValue(hints$), feet = useValue(feet$);
  const bank = useValue(bank$), exitPending = useValue(exitPending$);
  const controller = useValue(gamepadActive$);
  const padArgs = hintArgs(useValue(padHint$), ["LB/RB","RT/LT","D↑","D↓","Y","RT","normal"]);
  const px = useValue(padX$), py = useValue(padY$);
  const exitPrompt = exitPending && <div className={styles.exitPrompt}>{t(controller ? "pad.exit" : "hint.exit")}</div>;
  const tracers = useValue(tracers$);
  const flightHint = useValue(flightHint$), rotationKeys = useValue(rotationKeys$), takeoffHint = useValue(takeoffHint$);
  const controls = controller ? t("pad.flight", ...padArgs.slice(0, 5)) : t("hint.flight", ...hintArgs(flightHint, ["W/S", "T/G", "Q/E", "A/D", "F", "L", "P"]));
  const takeoffArgs = hintArgs(takeoffHint, ["W", "T", "S"]);
  const takeoff = controller ? t(padArgs[6] === "inverted" ? "pad.takeoffInverted" : "pad.takeoff", padArgs[5]) : t("takeoff.instructions", ...takeoffArgs);
  const noticeText = notice === "notice.landingFailed" ? t("notice.landingFailed")
    : notice === "notice.flightError" ? t("notice.flightError") : "";
  const placementText = placementReadout(instruments, t);
  if (stage === Stage.Flying) {
    return (
      <div ref={cityUI ? undefined : isolateFlightHud} className={styles.overlay + " " + styles.flightHud} onContextMenu={e => e.preventDefault()}>
        {exitPrompt}
        <BailoutHud />
        {seated && <>
        {flightReadout(instruments, t("a11y.flightInstruments"))}
        <div aria-label={t("a11y.artificialHorizon")} className={styles.horizon}
          style={{ transform: "translate(-50%, -50%) rotate(" + (-bank) + "deg)" }}>
          <div className={styles.wing} /><div className={styles.wing} />
        </div>
        <div className={styles.centerDot} aria-label={t("a11y.viewportCenter")} />
        {nx >= 0 && nx <= 1 && ny >= 0 && ny <= 1 &&
          <div className={styles.sight} aria-label={t("a11y.forwardDirection")}
            style={{ left: (nx * 100) + "%", top: (ny * 100) + "%" }}>+</div>}
        <div className={styles.aim} style={{ left: (50 + x * 22) + "%", top: (50 - y * 30) + "%" }} />
        {tracers && tracers.split(" ").map((point, index) => {
          const [u, v] = point.split(",").map(Number);
          return <div key={index} className={styles.tracer} style={{ left: u / 10 + "%", top: v / 10 + "%" }} />;
        })}
        {hints && <div className={styles.keys}>{hintLines(controls)}</div>}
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
      {stage === Stage.Preview && controller && px >= 0 && py >= 0 &&
        <div className={styles.padPointer} aria-label={t("pad.pointer")} style={{ left: (px * 100) + "%", top: (py * 100) + "%" }}>+</div>}
      <section className={styles.panel} aria-label="Runway Skylines">
        <header className={styles.header}>
          <div>
            <div className={styles.kicker}>RUNWAY / SKYLINES</div>
            <h2 className={styles.title}>Spitfire Mk Ia</h2>
          </div>
          <button className={styles.close} onClick={closeMenu} aria-label={t("menu.close")}>×</button>
        </header>
        {noticeText && <div className={styles.notice}>{panelLines(noticeText)}</div>}
        {stage === Stage.Preview && <div className={styles.card}>
          <div className={styles.cardTitle}>{t("placement.title")}</div>
          <p className={styles.intro}>{panelLines(controller ? t("pad.placement", padArgs[0], padArgs[1]) : t("placement.instructions", rotationKeys, 45, 2.5), 16, controller ? padArgs : [rotationKeys])}</p>
          <div className={styles.badge}>{panelLines(t("placement.badge", 450), 23)}</div>
        </div>}
        {stage === Stage.Placed && <div className={styles.card}>
          <div className={styles.cardTitle}>{t("takeoff.title")}</div>
          <p className={styles.intro}>{panelLines(takeoff, 16, takeoffArgs)}</p>
          <button className={styles.launch} onClick={startFlight}>{t("takeoff.button")}</button>
          <button className={styles.back} onClick={reposition}>{t("menu.reposition")}</button>
        </div>}
        {(stage === Stage.Preview || stage === Stage.Placed) && <div className={styles.options}>
          <div className={styles.kicker}>{t("menu.flightDisplay")}</div>
          <button className={styles.option} role="checkbox" aria-checked={cityUI} onClick={toggleCityUI}>
            {t("menu.cityUI")} <span className={styles.check}>{cityUI ? "✓" : ""}</span>
          </button>
          <button className={styles.option} role="checkbox" aria-checked={hints} onClick={toggleHints}>
            {t("menu.hints")} <span className={styles.check}>{hints ? "✓" : ""}</span>
          </button>
          <div className={styles.option} role="radiogroup" aria-label={t("menu.altitudeUnit")}>
            <span className={styles.optionLabel}>{t("menu.altitudeUnit")}</span>
            <div className={styles.units}>
              <button role="radio" aria-checked={!feet} onClick={useMeterUnit}>m</button>
              <button role="radio" aria-checked={feet} onClick={useFeetUnit}>ft</button>
            </div>
          </div>
        </div>}
        {placementText && <div className={styles.notice}>{panelLines(placementText)}</div>}
        <button className={styles.back} onClick={closeMenu}>{t("menu.back")}</button>
      </section>
    </div>
  );
}
