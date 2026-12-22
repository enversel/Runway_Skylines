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
  const map = find(Menu(), n => n.props.onMouseDown);
  map.props.onMouseDown({button: 2});
  map.props.onMouseDown({button: 0});
  values.Stage = 2;
  assert.equal(find(Menu(), n => n.props.onMouseDown), undefined);
  button(Menu(), "다시 배치").props.onClick();
  button(Menu(), "이륙 / Take off").props.onClick();
  Object.assign(values, { MenuOpen: false, Stage: 3, AimX: 1, AimY: -1, Tracers: "250,700 750,700" });
  assert.ok(find(Menu(), n => n.props.style?.left === "72%" && n.props.style.top === "80%"));
  assert.ok(find(Menu(), n => n.props.style?.left === "25%" && n.props.style.top === "70%"));
  values.Stage = 0;
  assert.equal(Menu(), null);
  values.MenuOpen = true;
  button(Menu(), "×").props.onClick();
  button(Menu(), "도시로 돌아가기 / Back to city").props.onClick();
  assert.deepEqual(actions, ["ToggleMenu","Place","Reposition","StartFlight","CloseMenu","CloseMenu"]);

  const cs = fs.readFileSync(new URL("../../RunwayUISystem.cs", import.meta.url), "utf8");
  assert.match(cs, /Group = "RunwaySkylines"/);
  for (const name of Object.keys(values)) assert.ok(cs.includes('>(Group, "' + name + '",'));
  for (const name of actions) assert.ok(cs.includes('TriggerBinding(Group, "' + name + '",'));
  assert.match(cs, /manager\.gameMode == GameMode\.Game && !manager\.isGameLoading/);
});
