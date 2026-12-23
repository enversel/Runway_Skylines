import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import React from "react";

const values = {}, actions = [];
const locales = ["en-US", "de-DE", "es-ES", "fr-FR", "ja-JP", "ko-KR", "pl-PL", "pt-BR", "ru-RU", "zh-HANS"];
const catalogs = Object.fromEntries(locales.map(locale => [
  locale, JSON.parse(fs.readFileSync(new URL("../../Lang/UI/" + locale + ".json", import.meta.url), "utf8"))
]));
let locale = "ko-KR";
let missingKey = null;
const translatedKeys = new Set();

globalThis.window = {
  React,
  "cs2/api": {
    bindValue(group, name, fallback) {
      if (group === "app") {
        assert.equal(name, "activeLocale");
        return { get value() { return locale; } };
      }
      assert.equal(group, "RunwaySkylines");
      values[name] = fallback;
      return { get value() { return values[name]; } };
    },
    useValue(binding) { return binding.value; },
    trigger(group, action) {
      assert.equal(group, "RunwaySkylines");
      actions.push(action);
    }
  },
  "cs2/l10n": {
    useLocalization() { return { translate(id, fallback) {
      assert.ok(id.startsWith("RunwaySkylines."));
      const key = id.slice("RunwaySkylines.".length);
      translatedKeys.add(key);
      if (missingKey === key) return null;
      assert.equal(fallback, catalogs["en-US"][key]);
      return catalogs[locale === "zh-CN" ? "zh-HANS" : locale]?.[key] ?? fallback;
    } }; }
  },
  "cs2/ui": { FloatingButton: () => null }
};

function find(node, predicate) {
  if (!React.isValidElement(node)) return;
  if (predicate(node)) return node;
  for (const child of React.Children.toArray(node.props.children)) {
    const match = find(child, predicate);
    if (match) return match;
  }
}
const button = (root, label) => find(root, n => n.type === "button" && n.props.children === label);
const allText = node => typeof node === "string" || typeof node === "number" ? String(node)
  : React.isValidElement(node) ? React.Children.toArray(node.props.children).map(allText).join(" ") : "";
const rendered = root => allText(root).replace(/\s+/g, " ").trim();
const textExists = (root, value) => rendered(root).includes(value);


test("compiled UI goes from preview to confirmed takeoff, HUD and exit", async () => {
  const ui = await import("../.test-build/RunwaySkylines.mjs");
  assert.equal(ui.hasCSS, true);
  assert.ok(fs.statSync(new URL("../.test-build/RunwaySkylines.css", import.meta.url)).size > 0);
  const entries = [];
  ui.default({ append(slot, component) { entries.push([slot, component]); } });
  assert.deepEqual(entries.map(([slot]) => slot), ["GameTopLeft", "Game"]);
  const Launcher = entries[0][1], Menu = entries[1][1];
  assert.equal(Menu(), null);
  const launcher = Launcher();
  assert.equal(launcher.props.selected, false);
  assert.ok(launcher.props.src.startsWith("data:image/png;base64,"));
  launcher.props.onSelect();
  Object.assign(values, { MenuOpen: true, Stage: 1 });
  assert.equal(Launcher().props.selected, true);
  assert.equal(button(Menu(), "이륙 / Take off"), undefined);
  values.RotationKeys = "J/K";
  const introLines = () => React.Children.toArray(find(Menu(), n => n.type === "p").props.children).map(n => n.props.children);
  assert.ok(introLines().join(" ").includes("J/K"));
  assert.ok(introLines().length > 1);
  const lineWidth = value => Array.from(value).reduce((n, ch) => n + (ch.charCodeAt(0) > 127 ? 1 : .65), 0);
  assert.ok(introLines().every(line => lineWidth(line) <= 16.001));
  assert.equal(introLines().join(" "), "평탄한 지면에 기체를 놓으세요. J/K로 45°, Shift+휠로 2.5°씩 회전하고 좌클릭으로 확정합니다.");
  values.RotationKeys = "VeryLongRemappedKeyboardKeyName/AnotherLongRemappedKeyName";
  assert.ok(introLines().every(line => lineWidth(line) <= 16.001));
  const map = find(Menu(), n => n.props.onMouseDown);
  map.props.onMouseDown({button: 2});
  map.props.onMouseDown({button: 0});
  values.Stage = 2;
  values.TakeoffHint = "I\nJ\nK";
  assert.equal(introLines().join(" "), "I로 가속하고 실속 기준 속도를 넘으면 J 또는 마우스로 기수를 올리세요. K는 감속과 지상 제동입니다.");
  values.TakeoffHint = "W\nT\nS";
  assert.equal(introLines().join(" "), "W로 가속하고 실속 기준 속도를 넘으면 T 또는 마우스로 기수를 올리세요. S는 감속과 지상 제동입니다.");
  assert.ok(introLines().every(line => lineWidth(line) <= 16.001));
  assert.equal(find(Menu(), n => n.props.onMouseDown), undefined);
  const controls = (role, label) => find(Menu(), n => n.props.role === role &&
    React.Children.toArray(n.props.children).some(x => typeof x === "string" && x.trim() === label));
  assert.equal(controls("checkbox", "CS2 기본 UI").props["aria-checked"], true);
  controls("checkbox", "CS2 기본 UI").props.onClick();
  controls("checkbox", "조작법 표시").props.onClick();
  controls("radio", "ft").props.onClick();
  Object.assign(values, { CityUI: false, Hints: false, Feet: true });
  assert.equal(controls("radio", "ft").props["aria-checked"], true);
  assert.equal(controls("radio", "m").props["aria-checked"], false);
  controls("radio", "m").props.onClick();
  button(Menu(), "다시 배치").props.onClick();
  button(Menu(), "이륙 / Take off").props.onClick();
  Object.assign(values, { MenuOpen: false, Stage: 3, AimX: 1, AimY: -1, Tracers: "250,700 750,700" });
  assert.ok(find(Menu(), n => n.props["aria-label"] === "화면 중앙"));
  assert.equal(find(Menu(), n => n.props["aria-label"] === "기체 기수 방향"), undefined);
  Object.assign(values, { NoseX: .64, NoseY: .28 });
  const nose = find(Menu(), n => n.props["aria-label"] === "기체 기수 방향");
  assert.equal(nose.props.style.left, "64%");
  assert.ok(Math.abs(parseFloat(nose.props.style.top) - 28) < .001);
  assert.equal(nose.props.children, "+");
  assert.ok(find(Menu(), n => n.props.style?.left === "72%" && n.props.style.top === "80%"));
  assert.ok(find(Menu(), n => n.props.style?.left === "25%" && n.props.style.top === "70%"));
  assert.equal(textExists(Menu(), "W/S 출력"), false);
  const layers = new Set();
  const bind = Menu().ref;
  bind({parentElement: {classList: {add: name => layers.add(name), remove: name => layers.delete(name)}}});
  assert.equal(layers.size, 1);
  bind(null);
  assert.equal(layers.size, 0);
  Object.assign(values, { Hints: true, CityUI: true, Bank: 32, ExitPending: true });
  assert.ok(find(Menu(), n => n.props.style?.transform?.includes("rotate(-32deg)")));
  assert.ok(find(Menu(), n => n.props.children === "종료하려면 Esc를 한 번 더 누르세요"));
  values.FlightHint = "I/K\nT/G\nJ/L\nA/D\nF\nL\nP";
  assert.ok(textExists(Menu(), "I/K 출력"));
  assert.ok(textExists(Menu(), "J/L 요"));
  const telemetry = (label) => find(Menu(), n => n.props["data-telemetry"] === label);
  values.Instruments = "3인칭   비행   231 km/h   AGL 642 m   출력 100%   실속 기준 130 km/h\n플랩 접힘   기어 전개   뱅크 -8°   발사 0";
  assert.equal(telemetry("THR").props.children, "100%");
  assert.equal(telemetry("THR").props.className, undefined);
  assert.equal(telemetry("SPD").props.children, "231 km/h");
  assert.equal(telemetry("AGL").props.children, "642 m");
  assert.equal(telemetry("STALL").props.children, "130 km/h");
  assert.equal(telemetry("FLAPS").props.children, "UP");
  assert.equal(telemetry("GEAR").props.children, "DOWN");
  assert.equal(telemetry("BANK").props.children, "-8 deg");
  assert.equal(telemetry("VIEW").props.children, "3RD PERSON");
  assert.equal(telemetry("MODE").props.children, "FLIGHT");
  const original = values.Instruments;
  values.Instruments = original.replace("642 m", "2106 ft").replace("기어 전개", "기어 작동");
  assert.equal(telemetry("AGL").props.children, "2106 ft");
  assert.equal(telemetry("GEAR").props.children, "MOVING");
  for (const [rawMode, hudMode] of [["지상", "GROUND"], ["실속", "STALL"], ["둘러보기", "LOOK"], ["비행", "FLIGHT"]]) {
    values.Instruments = original.replace("3인칭", "1인칭").replace("비행", rawMode)
      .replace("플랩 접힘", "플랩 전개").replace("기어 전개", "기어 접힘");
    assert.equal(telemetry("FLAPS").props.children, "DOWN");
    assert.equal(telemetry("GEAR").props.children, "UP");
    assert.equal(telemetry("VIEW").props.children, "1ST PERSON");
    assert.equal(telemetry("MODE").props.children, hudMode);
    for (const label of ["THR", "SPD", "AGL", "STALL", "FLAPS", "GEAR", "BANK", "VIEW", "MODE"])
      assert.match(telemetry(label).props.children, /^[ -~]+$/, label + " stays ASCII");
  }
  values.Instruments = original.replace("3인칭", "미래시점").replace("비행", "새모드");
  assert.equal(telemetry("VIEW").props.children, "--");
  assert.equal(telemetry("MODE").props.children, "--");
  values.Instruments = original;
  values.Instruments = values.Instruments.replace("출력 100%", "WEP 110%");
  assert.equal(telemetry("THR").props.children, "110% WEP");
  assert.match(telemetry("THR").props.className, /runway_wep_/);
  values.Instruments = values.Instruments.replace("WEP 110%", "WEP 100%");
  assert.match(telemetry("THR").props.className, /runway_wep_/);
  // Bailout component has a hold-to-confirm progress state, and hides aircraft HUD
  // in both descent views. The nested functional component is evaluated with mock hooks.
  const bailHud = () => {
    const component = find(Menu(), n => typeof n.type === "function");
    return component?.type(component.props);
  };
  Object.assign(values, { BailPhase: 0, BailProgress: .5 });
  assert.ok(find(bailHud(), n => n.props.style?.width === "50%"));
  Object.assign(values, { BailPhase: 0, BailProgress: 0 });
  assert.equal(bailHud(), null);
  Object.assign(values, { BailPhase: 1, BailAltitude: 500, BailThirdPerson: false, Feet: false });
  assert.ok(find(bailHud(), n => n.props.children === "자유낙하"));
  assert.ok(find(bailHud(), n => n.props.children === "AGL 500 m · 1인칭"));
  assert.ok(find(bailHud(), n => n.props.children === "WASD 이동 · P 시점"));
  assert.equal(find(bailHud(), n => typeof n.props.children === "string" && n.props.children.includes("둘러보기")), undefined);
  assert.equal(telemetry("THR"), undefined);
  assert.equal(find(Menu(), n => n.props["aria-label"] === "화면 중앙"), undefined);
  Object.assign(values, { BailPhase: 2, BailThirdPerson: true });
  assert.ok(find(bailHud(), n => n.props.children === "낙하산 전개"));
  Object.assign(values, { BailPhase: 3, BailAltitude: 0 });
  assert.ok(find(bailHud(), n => n.props.children === "착지 완료"));
  values.BailPhase = 0;
  // On entry the C# HUD may still have an empty value for a frame.
  values.Instruments = "";
  assert.equal(telemetry("THR"), undefined);
  values.Stage = 0;
  assert.equal(Menu(), null);
  values.MenuOpen = true;
  button(Menu(), "×").props.onClick();
  button(Menu(), "도시로 돌아가기 / Back to city").props.onClick();
  assert.deepEqual(actions, ["ToggleMenu","Place","ToggleCityUI","ToggleHints","UseFeet","UseMeters","Reposition","StartFlight","CloseMenu","CloseMenu"]);

  const cs = fs.readFileSync(new URL("../../RunwayUISystem.cs", import.meta.url), "utf8");
  assert.match(cs, /Group = "RunwaySkylines"/);
  for (const name of Object.keys(values)) assert.ok(cs.includes('>(Group, "' + name + '",'));
  for (const name of actions) assert.ok(cs.includes('TriggerBinding(Group, "' + name + '",'));
  assert.match(cs, /manager\.gameMode == GameMode\.Game && !manager\.isGameLoading/);
  assert.match(cs, /_notice.Update\("notice.landingFailed"\)/);
  assert.match(cs, /_notice.Update\("notice.flightError"\)/);
  const setting = fs.readFileSync(new URL("../../Setting.cs", import.meta.url), "utf8");
  assert.ok(setting.includes('TakeoffHint => string.Join("\\n"'));
  assert.ok(setting.includes('FlightHint => string.Join("\\n"'));
  const controller = fs.readFileSync(new URL("../../FlightController.cs", import.meta.url), "utf8");
  assert.ok(controller.includes('return "placement.noPoint"'));
  assert.ok(controller.includes('FormattableString.Invariant($"placement.point|'));

});

test("all ten UI catalogs match keys and placeholders", () => {
  const fallback = catalogs["en-US"];
  const expectedKeys = Object.keys(fallback).sort();
  const placeholders = str => [...str.matchAll(/\{(\d+)\}/g)].map(m=>m[1]).sort();
  assert.equal(expectedKeys.length, 42);
  for (const language of locales) {
    const catalog = catalogs[language];
    assert.deepEqual(Object.keys(catalog).sort(), expectedKeys, language);
    for (const key of expectedKeys) {
      assert.equal(typeof catalog[key], "string");
      assert.ok(catalog[key].trim().length > 0, language + ":" + key);
      assert.deepEqual(placeholders(catalog[key]), placeholders(fallback[key]), language + ":" + key);
    }
  }
});

test("compiled UI follows each active game locale and preserves remapped keys/ASCII instruments", async () => {
  const ui = await import("../.test-build/RunwaySkylines.mjs");
  const components = [];
  ui.default({ append(slot, component) { components.push(component); } });
  const Menu = components[1], Launcher = components[0];
  const lines = root => React.Children.toArray(find(root, n=>n.type === "p").props.children).map(n=>n.props.children);
  const lineWidth = value => Array.from(value).reduce((n,ch) => n + (ch.charCodeAt(0) > 127 ? 1 : .65), 0);
  const noPlaceholders = root => assert.doesNotMatch(rendered(root), /\{\d+\}|RunwaySkylines\./);
  const bailHud = () => {
    const component = find(Menu(), n => typeof n.type === "function");
    return component?.type(component.props);
  };
  for (const lang of [...locales, "zh-CN", "xx-XX"]) {
    locale = lang;
    const catalog = catalogs[lang === "zh-CN" ? "zh-HANS" : lang] ?? catalogs["en-US"];
    Object.assign(values, {
      Stage: 1, MenuOpen: true, ExitPending: false, Notice: "", Instruments: "placement.noPoint",
      RotationKeys: "I/K", Hints: true, Feet: false, CityUI: true, BailPhase: 0, BailProgress: 0
    });
    assert.equal(Launcher().props.tooltipLabel, "Runway Skylines");
    const preview = Menu();
    assert.ok(find(preview, n => n.props["aria-label"] === catalog["menu.close"]));
    for (const key of ["placement.title", "menu.hints", "menu.cityUI", "menu.flightDisplay", "menu.altitudeUnit", "menu.back"]) {
      assert.ok(textExists(preview, catalog[key]), lang + " " + key);
    }
    assert.ok(textExists(preview, "I/K"));
    const angle = /^(de|es|fr|pl|pt|ru)-/.test(lang) ? "2,5°" : "2.5°";
    assert.ok(textExists(preview, angle), lang + " angle");
    assert.ok(lines(preview).every(line => lineWidth(line) <= 16.001));
    assert.ok(textExists(preview, "450"));
    // No raw placement/notice protocol keys appear to players.
    assert.equal(textExists(preview, "placement.noPoint"), false);
    noPlaceholders(preview);
    values.Instruments = "placement.point|042|123";
    assert.ok(textExists(Menu(), "042°"));
    assert.ok(textExists(Menu(), "123"));
    assert.equal(textExists(Menu(), "placement.point"), false);
    values.Notice = "notice.landingFailed";
    assert.equal(textExists(Menu(), values.Notice), false);
    values.Notice = "notice.flightError";
    assert.equal(textExists(Menu(), values.Notice), false);
    values.Notice = "";
    Object.assign(values, { Stage: 2, TakeoffHint: "Ctrl+F12\nShift+F11\nAlt+F10" });
    const ready = Menu();
    assert.ok(button(ready, catalog["takeoff.button"]));
    assert.ok(button(ready, catalog["menu.reposition"]));
    assert.ok(textExists(ready, catalog["takeoff.title"]));
    assert.ok(lines(ready).join(" ").includes("Ctrl+F12"));
    assert.ok(lines(ready).join(" ").includes("Shift+F11"));
    assert.ok(lines(ready).join(" ").includes("Alt+F10"));
    assert.ok(lines(ready).every(line => lineWidth(line) <= 16.001));
    noPlaceholders(ready);
    Object.assign(values, {
      Stage: 3, MenuOpen: false, NoseX: .5, NoseY: .5, ExitPending: true,
      FlightHint: "I/K\nT/G\nQ/E\nA/D\nF\nL\nP",
      Instruments: "3인칭   비행   231 km/h   AGL 642 m   WEP 110%   실속 기준 130 km/h\n플랩 접힘   기어 전개   뱅크 -8°   발사 0"
    });
    const flying = Menu();
    assert.ok(textExists(flying, catalog["hint.exit"]));
    assert.ok(textExists(flying, "I/K"));
    for (const key of ["a11y.flightInstruments", "a11y.artificialHorizon", "a11y.viewportCenter", "a11y.forwardDirection"])
      assert.ok(find(flying, n=>n.props["aria-label"] === catalog[key]), lang + ":" + key);
    for (const [key, val] of [["THR","110% WEP"], ["SPD","231 km/h"], ["AGL","642 m"], ["STALL","130 km/h"], ["FLAPS","UP"], ["GEAR","DOWN"], ["BANK","-8 deg"], ["VIEW","3RD PERSON"], ["MODE","FLIGHT"]])
      assert.equal(find(flying,n=>n.props["data-telemetry"]===key).props.children, val);
    noPlaceholders(flying);
    Object.assign(values, { BailPhase: 0, BailProgress: .5 });
    const progress = bailHud();
    assert.equal(progress.props["aria-label"], catalog["bailout.progressLabel"]);
    assert.ok(textExists(progress, catalog["bailout.warning"]));
    assert.ok(textExists(progress, /^(de|es|fr|pl|pt|ru)-/.test(lang) ? "1,5" : "1.5"));
    noPlaceholders(progress);
    Object.assign(values, { BailPhase: 1, BailAltitude: 100, BailThirdPerson: false, Feet: false });
    assert.ok(textExists(bailHud(), catalog["bailout.freefall"]));
    assert.ok(textExists(bailHud(), catalog["bailout.viewFirst"]));
    assert.ok(textExists(bailHud(), "100 m"));
    assert.ok(textExists(bailHud(), catalog["bailout.controls"]));
    assert.ok(textExists(bailHud(), catalog["bailout.autoReturn"]));
    assert.equal(find(Menu(), n=>n.props["data-telemetry"]==="THR"), undefined);
    noPlaceholders(bailHud());
    Object.assign(values, { BailPhase: 2, BailThirdPerson: true, Feet: true });
    assert.ok(textExists(bailHud(), catalog["bailout.parachute"]));
    assert.ok(textExists(bailHud(), catalog["bailout.viewThird"]));
    assert.ok(textExists(bailHud(), "328 ft"));
    values.BailPhase = 3;
    assert.ok(textExists(bailHud(), catalog["bailout.landed"]));
    Object.assign(values, { GamepadActive: true, Stage: 1, MenuOpen: true, BailPhase: 0, BailProgress: 0,
      PadX: .5, PadY: .25, PadHint: "L1/R1\nR2/L2\nD↑\nD↓\nTriangle\nR2\nnormal" });
    const padPreview = Menu();
    const padPointer = find(padPreview, n => n.props["aria-label"] === catalog["pad.pointer"]);
    assert.equal(padPointer.props.style.left, "50%");
    assert.equal(padPointer.props.style.top, "25%");
    assert.ok(textExists(padPreview, "L1/R1"));
    noPlaceholders(padPreview);
    values.Stage = 2;
    assert.ok(textExists(Menu(), "R2"));
    noPlaceholders(Menu());
    assert.equal(lines(Menu()).join("").replace(/\s/g, ""), catalog["pad.takeoff"].replace("{0}", "R2").replace(/\s/g, ""));
    assert.ok(lines(Menu()).every(line => lineWidth(line) <= 16.001));
    values.PadHint = "L1/R1\nR2/L2\nD↑\nD↓\nTriangle\nR2\ninverted";
    // The actual alternate instruction is exercised for every UI language.
    assert.equal(lines(Menu()).join("").replace(/\s/g, ""), catalog["pad.takeoffInverted"].replace("{0}", "R2").replace(/\s/g, ""));
    assert.ok(lines(Menu()).every(line => lineWidth(line) <= 16.001));
    noPlaceholders(Menu());
    values.PadHint = "L1/R1\nR2/L2\nD↑\nD↓\nTriangle\nR2\nnormal";
    Object.assign(values, { Stage: 3, MenuOpen: false, ExitPending: true });
    assert.ok(textExists(Menu(), catalog["pad.exit"]));
    assert.ok(textExists(Menu(), "R2/L2"));
    assert.ok(textExists(Menu(), "Triangle"));
    noPlaceholders(Menu());
    values.BailProgress = .5;
    assert.ok(textExists(bailHud(), catalog["pad.bailout"]));
    Object.assign(values, { BailPhase: 1, BailProgress: 0 });
    assert.ok(textExists(bailHud(), "Triangle"));
    noPlaceholders(bailHud());
    Object.assign(values, { GamepadActive: false, BailPhase: 0, PadX: -1, PadY: -1 });
  }
  // Explicit missing translation, even for a supported language, falls back to English.
  locale = "ko-KR";
  missingKey = "menu.back";
  Object.assign(values, { Stage: 1, MenuOpen: true, BailPhase: 0 });
  assert.ok(button(Menu(), catalogs["en-US"]["menu.back"]));
  missingKey = null;
  assert.deepEqual([...translatedKeys].sort(), Object.keys(catalogs["en-US"]).sort());
});
