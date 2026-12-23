import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import React from "react";

const values = {}, actions = [];
globalThis.window = {
  React,
  "cs2/api": {
    bindValue(group, name, fallback) {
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
  values.TakeoffHint = "I/J/K custom takeoff";
  assert.equal(introLines().join(" "), values.TakeoffHint);
  values.TakeoffHint = "W로 가속하고 실속 기준 속도를 넘으면 T 또는 마우스로 기수를 올리세요. S는 감속과 지상 제동입니다.";
  assert.equal(introLines().join(" "), values.TakeoffHint);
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
  assert.ok(find(Menu(), n => n.props["aria-label"] === "Viewport center"));
  assert.equal(find(Menu(), n => n.props["aria-label"] === "Aircraft forward direction"), undefined);
  Object.assign(values, { NoseX: .64, NoseY: .28 });
  const nose = find(Menu(), n => n.props["aria-label"] === "Aircraft forward direction");
  assert.equal(nose.props.style.left, "64%");
  assert.ok(Math.abs(parseFloat(nose.props.style.top) - 28) < .001);
  assert.equal(nose.props.children, "+");
  assert.ok(find(Menu(), n => n.props.style?.left === "72%" && n.props.style.top === "80%"));
  assert.ok(find(Menu(), n => n.props.style?.left === "25%" && n.props.style.top === "70%"));
  assert.equal(find(Menu(), n => n.props.children === values.FlightHint), undefined);
  const layers = new Set();
  const bind = Menu().ref;
  bind({parentElement: {classList: {add: name => layers.add(name), remove: name => layers.delete(name)}}});
  assert.equal(layers.size, 1);
  bind(null);
  assert.equal(layers.size, 0);
  Object.assign(values, { Hints: true, CityUI: true, Bank: 32, ExitPending: true });
  assert.ok(find(Menu(), n => n.props.style?.transform?.includes("rotate(-32deg)")));
  assert.ok(find(Menu(), n => n.props.children === "종료하려면 Esc를 한 번 더 누르세요"));
  values.FlightHint = "I/K power · J/L yaw";
  assert.ok(find(Menu(), n => n.props.children === values.FlightHint));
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
  assert.equal(find(Menu(), n => n.props["aria-label"] === "Viewport center"), undefined);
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
});
