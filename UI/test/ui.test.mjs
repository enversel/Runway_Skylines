import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import React from "react";

let open = false;
const events = [];
const binding = { get value() { return open; } };
globalThis.window = {
  React,
  "cs2/api": {
    bindValue(group, name, fallback) {
      assert.deepEqual([group, name, fallback], ["RunwaySkylines", "MenuOpen", false]);
      return binding;
    },
    useValue(valueBinding) { return valueBinding.value; },
    trigger(group, action) {
      assert.equal(group, "RunwaySkylines");
      events.push(action);
      if (action === "ToggleMenu") open = !open;
      else if (action === "CloseMenu") open = false;
      else assert.fail("Unexpected action");
    }
  },
  "cs2/ui": { FloatingButton: () => null }
};

test("compiled module registers one in-game launcher and one menu", async () => {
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
  assert.equal(Launcher().props.selected, true);

  const rendered = Menu();
  const header = rendered.props.children[0];
  const close = header.props.children[1];
  const disabled = rendered.props.children[3].props.children[2];
  assert.equal(disabled.props.disabled, true);
  close.props.onClick();
  assert.equal(Menu(), null);

  Launcher().props.onSelect();
  const back = Menu().props.children.at(-1);
  back.props.onClick();
  assert.equal(Menu(), null);
  Launcher().props.onSelect();
  Launcher().props.onSelect();
  assert.equal(Menu(), null);
  assert.deepEqual(events, ["ToggleMenu", "CloseMenu", "ToggleMenu", "CloseMenu", "ToggleMenu", "ToggleMenu"]);
});

test("UI binding names match the C# prototype", () => {
  const cs = fs.readFileSync(new URL("../../RunwayUISystem.cs", import.meta.url), "utf8");
  assert.match(cs, /Group = "RunwaySkylines"/);
  assert.match(cs, /ValueBinding<bool>\(Group, "MenuOpen", false\)/);
  assert.match(cs, /TriggerBinding\(Group, "ToggleMenu", ToggleMenu\)/);
  assert.match(cs, /TriggerBinding\(Group, "CloseMenu", CloseMenu\)/);
  assert.match(cs, /manager\.gameMode == GameMode\.Game && !manager\.isGameLoading/);
});
