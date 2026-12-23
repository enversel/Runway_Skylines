import React from "react";
import { useValue } from "cs2/api";
import { BailPhase, bailPhase$, bailProgress$, bailAltitude$, bailThirdPerson$, feet$ } from "./bindings";
import styles from "./bailout.module.css";

export function BailoutHud() {
  const phase = useValue(bailPhase$);
  const progress = useValue(bailProgress$);
  const altitude = useValue(bailAltitude$);
  const thirdPerson = useValue(bailThirdPerson$);
  const feet = useValue(feet$);
  if (phase === BailPhase.Seated && progress <= 0) return null;
  if (phase === BailPhase.Seated) {
    const amount = Math.round(Math.max(0, Math.min(1, progress)) * 100);
    return <div className={styles.progress} role="status" aria-label="탈출까지">
      <div className={styles.warning}>기체 탈출 · J 계속 누르기</div>
      <div className={styles.track}><div className={styles.bar} style={{ width: amount + "%" }} /></div>
      <div className={styles.count}>{Math.max(0, 3 * (1 - progress)).toFixed(1)}초 남음 · 취소하려면 놓기</div>
    </div>;
  }
  const title = phase === BailPhase.Landed ? "착지 완료" : phase === BailPhase.Parachute ? "낙하산 전개" : "자유낙하";
  // Cohtml can wrap adjacent React text nodes separately. Use each full
  // line as a single string, as in the verified placement instructions.
  const height = `AGL ${Math.round(feet ? altitude / .3048 : altitude)} ${feet ? "ft" : "m"} · ${thirdPerson ? "3인칭" : "1인칭"}`;
  return <div className={styles.status}>
    <div className={styles.title}>{title}</div>
    <div className={styles.statusLine}>{height}</div>
    <div className={styles.statusLine}>WASD 이동 · P 시점</div>
    <div className={styles.statusLine}>C 유지 둘러보기 · 착지 시 자동 복귀</div>
  </div>;
}
