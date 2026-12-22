import React from "react";
import { useValue } from "cs2/api";
import { FloatingButton } from "cs2/ui";
import { closeMenu, menuOpen$, toggleMenu } from "./bindings";
import { toolbarIcon } from "./toolbar-icon";
import styles from "./menu.module.css";

export function RunwayLauncher() {
  const open = useValue(menuOpen$);
  return <FloatingButton src={toolbarIcon} style={{ flexShrink: 0 }}
    selected={open} onSelect={toggleMenu} tooltipLabel="Runway Skylines" />;
}

export function RunwayMenu() {
  if (!useValue(menuOpen$)) return null;
  return (
    <section className={styles.panel} aria-label="Runway Skylines">
      <header className={styles.header}>
        <div>
          <div className={styles.kicker}>RUNWAY / SKYLINES</div>
          <h2 className={styles.title}>Runway Skylines</h2>
        </div>
        <button className={styles.close} onClick={closeMenu} aria-label="닫기 / Close">×</button>
      </header>
      <div className={styles.badge}>M0 · v0.0.1 · PROTOTYPE</div>
      <p className={styles.intro}>도시를 하늘에서 다시 만나세요.<br />See your city from above.</p>
      <div className={styles.card}>
        <div className={styles.cardTitle}>자유비행 / Free flight</div>
        <div className={styles.sub}>이륙·착륙 선택 기능은 개발 예정입니다.<br />Takeoff and landing selection: planned.</div>
        <button className={styles.unavailable} disabled>준비 중 / Coming soon</button>
      </div>
      <p className={styles.notice}>현재는 메뉴 진입·종료만 가능합니다. 도시 상태는 변경되지 않습니다.</p>
      <button className={styles.back} onClick={closeMenu}>도시로 돌아가기 / Back to city</button>
    </section>
  );
}
