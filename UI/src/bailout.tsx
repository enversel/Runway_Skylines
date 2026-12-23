import React from "react";
import { useValue } from "cs2/api";
import { BailPhase, bailPhase$, bailProgress$, bailAltitude$, bailThirdPerson$, feet$, gamepadActive$, padHint$ } from "./bindings";
import styles from "./bailout.module.css";
import { useText } from "./text";

export function BailoutHud() {
  const { t, number } = useText();
  const phase = useValue(bailPhase$);
  const progress = useValue(bailProgress$);
  const altitude = useValue(bailAltitude$);
  const thirdPerson = useValue(bailThirdPerson$);
  const feet = useValue(feet$);
  const controller = useValue(gamepadActive$);
  const padView = useValue(padHint$).split("\n")[4] || "Y";
  if (phase === BailPhase.Seated && progress <= 0) return null;
  if (phase === BailPhase.Seated) {
    const amount = Math.round(Math.max(0, Math.min(1, progress)) * 100);
    return <div className={styles.progress} role="status" aria-label={t("bailout.progressLabel")}>
      <div className={styles.warning}>{t(controller ? "pad.bailout" : "bailout.warning")}</div>
      <div className={styles.track}><div className={styles.bar} style={{ width: amount + "%" }} /></div>
      <div className={styles.count}>{t("bailout.count", number(Math.max(0, 3 * (1 - progress)), 1))}</div>
    </div>;
  }
  const title = phase === BailPhase.Landed ? t("bailout.landed") : phase === BailPhase.Parachute ? t("bailout.parachute") : t("bailout.freefall");
  // Cohtml can wrap adjacent React text nodes separately. Use each full
  // line as a single string, as in the verified placement instructions.
  const height = t("bailout.height", Math.round(feet ? altitude / .3048 : altitude), feet ? "ft" : "m",
    t(thirdPerson ? "bailout.viewThird" : "bailout.viewFirst"));
  return <div className={styles.status}>
    <div className={styles.title}>{title}</div>
    <div className={styles.statusLine}>{height}</div>
    <div className={styles.statusLine}>{controller ? t("pad.descent", padView) : t("bailout.controls")}</div>
    <div className={styles.statusLine}>{t("bailout.autoReturn")}</div>
  </div>;
}
