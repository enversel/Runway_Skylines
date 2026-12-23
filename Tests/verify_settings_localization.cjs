/**
 * Native catalog/registration regression tests; no npm packages or game DLLs.
 *   node Tests/verify_settings_localization.cjs
 *   node Tests/verify_settings_localization.cjs --mock  # additionally .NET 8 SDK
 */
const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const { spawnSync } = require("node:child_process");

const root = path.resolve(__dirname, "..");
const read = (...parts) => fs.readFileSync(path.join(root, ...parts), "utf8");
const localeIds = ["en-US", "de-DE", "es-ES", "fr-FR", "ja-JP", "ko-KR",
  "pl-PL", "pt-BR", "ru-RU", "zh-HANS"];
const settingsDir = path.join(root, "Lang", "Settings");
const native = read("SettingsLocale.cs");
const setting = read("Setting.cs");
const project = read("RunwaySkylines.csproj");
const sorted = xs => [...xs].sort();
assert.deepEqual(sorted(fs.readdirSync(settingsDir)), sorted(localeIds.map(id => id + ".json")));

const labels = new Set([...native.matchAll(/L\("(settings\.[^"]+)"\)/g)].map(m => m[1]));
const optionProperties = [...native.matchAll(/AddOption\(entries, nameof\(Setting\.(\w+)\)\)/g)].map(m => m[1]);
const remapProperties = [...native.matchAll(/Add\(entries, nameof\(Setting\.(\w+)\), Setting\.(\w+)\)/g)];
assert.ok(optionProperties.length, "missing regular settings registrations");
for (const property of optionProperties) {
  labels.add(`settings.${property}.label`);
  labels.add(`settings.${property}.desc`);
  assert.match(setting, new RegExp(`public\\s+\\w+\\s+${property}\\s*\\{`));
}
// Persisted controls are two different bools on their respective tabs; the
// game has no special keyboard/pad detection requirement for these switches.
assert.match(setting, /SettingsUISection\(TabKeyboard, GroupKeys\)\]\s*public bool InvertKeyboardPitch \{ get; set; \}/);
assert.match(setting, /SettingsUISection\(TabController, GroupPad\)\]\s*public bool InvertControllerPitch \{ get; set; \}/);
assert.match(setting, /SetDefaults\(\)[\s\S]+?InvertKeyboardPitch = false;[\s\S]+?InvertControllerPitch = false;/);
assert.match(setting, /ActualPitchUp => KeyboardPitchInverted \? FlightKey.PitchDown : FlightKey.PitchUp/);
assert.match(setting, /TakeoffHint[\s\S]+?KeyLabel\(ActualPitchUp\)/);
assert.match(read("FlightController.cs"), /Pitch = GamepadControls.Pitch\([\s\S]+?pad.Left.Y, Setting.KeyboardPitchInverted, Setting.ControllerPitchInverted\)/);
const declaredBindings = [...setting.matchAll(/\[SettingsUIKeyboardBinding\([^\n]+, (\w+)\)\]\s*public ProxyBinding (\w+)\s*\{/g)];
assert.deepEqual(sorted(remapProperties.map(m => m[1]+":"+m[2])),
  sorted(declaredBindings.map(m => m[2]+":"+m[1])),
  "native keybinding properties and action IDs must all be localized");
for (const [, property] of remapProperties) labels.add(`settings.${property}.label`);
const padProperties = [...native.matchAll(/AddPad\(entries, nameof\(Setting\.(\w+)\), Setting\.(\w+)\)/g)];
const padBindings = [...setting.matchAll(/\[SettingsUIGamepadBinding\(BindingGamepad\.(\w+), (\w+)\)\]\s*public ProxyBinding (\w+)\s*\{/g)];
assert.equal(padProperties.length, 7, "seven remappable controller buttons");
assert.deepEqual(sorted(padProperties.map(m => m[1]+":"+m[2])),
  sorted(padBindings.map(m => m[3]+":"+m[2])), "controller bindings and actions must be localized");
assert.deepEqual(sorted(padBindings.map(m=>m[1])),
  sorted(["RightTrigger","LeftTrigger","LeftShoulder","RightShoulder","DpadUp","DpadDown","North"]),
  "controller defaults must not reuse fixed exit/bailout/accept controls");
for (const [, property] of padProperties) labels.add(`settings.${property}.label`);
assert.match(setting, /SettingsUITabOrder\(typeof\(Setting\), nameof\(GetTabOrder\)\)/);
assert.match(setting, /Gamepad\.all\.Count > 0\s*\? new\[\] \{ TabController, TabKeyboard, TabGeneral \}\s*:\s*new\[\] \{ TabKeyboard, TabController, TabGeneral \}/);


const load = locale => {
  const raw = read("Lang", "Settings", locale + ".json");
  // Flat JSON dictionary: reject duplicate keys before JSON.parse can hide them.
  const parsed = JSON.parse(raw);
  const rawKeys = [...raw.matchAll(/^\s*"([^"]+)"\s*:/gm)].map(m => m[1]);
  assert.equal(rawKeys.length, Object.keys(parsed).length, `${locale} duplicate keys`);
  return parsed;
};
const en = load("en-US");
assert.deepEqual(sorted(Object.keys(en)), sorted(labels), "English settings keys vs code");
const placeholders = value => sorted(value.match(/\{\d+\}/g) || []);
for (const locale of localeIds) {
  const catalog = load(locale);
  assert.deepEqual(sorted(Object.keys(catalog)), sorted(labels), locale + " key parity");
  for (const [key, value] of Object.entries(catalog)) {
    assert.equal(typeof value, "string", locale + " " + key);
    assert.ok(value.trim(), locale + " " + key + " is blank");
    assert.deepEqual(placeholders(value), placeholders(en[key]), locale + " " + key + " placeholders");
  }
}
for (const group of ["Settings", "UI"]) {
  assert.ok(project.includes(`<EmbeddedResource Include="Lang/${group}/*.json" LogicalName="RunwaySkylines.Lang.${group}.%(Filename)%(Extension)"`),
    group + " catalogs must ship embedded in the game DLL");
}
assert.ok(project.includes('<Reference Include="Newtonsoft.Json"><Private>false</Private></Reference>'));
for (const locale of localeIds) assert.ok(native.includes(`"${locale}"`), locale + " native registration");
for (const helper of ["GetSettingsLocaleID", "GetOptionTabLocaleID", "GetOptionGroupLocaleID",
  "GetBindingMapLocaleID", "GetOptionLabelLocaleID", "GetOptionDescLocaleID",
  "GetBindingKeyLocaleID", "GetBindingKeyHintLocaleID"]) assert.ok(native.includes(helper), helper);
assert.match(native, /manager\.GetSupportedLocales\(\)/);
assert.match(native, /manager\.AddSource\(locale, new MemorySource\(prefixed\)\)/);
console.log(`Native settings: ${labels.size} keys x ${localeIds.length} languages; catalog parity, bindings, resource packaging verified.`);

if (process.argv.includes("--mock")) {
  // Fixture game API + real SettingsLocale.cs and real embedded catalogs.
  // The dotnet SDK already contains Newtonsoft.Json for SDK tooling; use its
  // assembly from MSBuildSDKsPath so the harness does not download packages.
  // The fixture lives in .cs.txt to avoid accidental FlightTests compilation.
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "runway-localization-"));
  try {
    fs.copyFileSync(path.join(root, "SettingsLocale.cs"), path.join(tmp, "SettingsLocale.cs"));
    fs.copyFileSync(path.join(__dirname, "native_localization_mock.cs.txt"), path.join(tmp, "Stubs.cs"));
    fs.mkdirSync(path.join(tmp, "Lang", "Settings"), {recursive:true});
    fs.mkdirSync(path.join(tmp, "Lang", "UI"), {recursive:true});
    for (const locale of localeIds) {
      fs.copyFileSync(path.join(settingsDir, locale+".json"), path.join(tmp, "Lang", "Settings", locale+".json"));
      const texts = locale==="en-US" ? {"fixture.translated":"English", "fixture.fallback":"English only", "fixture.blank":"English blank fallback"} :
        locale==="ko-KR" ? {"fixture.translated":"한국어", "fixture.blank":""} :
        locale==="zh-HANS" ? {"fixture.translated":"中文"} : {};
      fs.writeFileSync(path.join(tmp, "Lang", "UI", locale+".json"), JSON.stringify(texts), "utf8");
    }
    // Invoke Roslyn directly; no restore, NuGet source access or SDK first-run
    // state is needed. This also works in restricted Linux development sandboxes.
    const run = (args, capture=false) => {
      const result = spawnSync("dotnet", args,
        {cwd:tmp, encoding:"utf8", stdio:capture ? "pipe" : "inherit"});
      if (result.error) throw result.error;
      assert.equal(result.status, 0, "dotnet " + args[0] + " failed: " + (result.stderr || ""));
      return result.stdout || "";
    };
    const versionOrder = (a,b) => a.localeCompare(b, "en", {numeric:true});
    const sdks = [...run(["--list-sdks"],true).matchAll(/^(8\.0\.\S+) \[([^\]]+)\]/gm)]
      .sort((a,b) => versionOrder(a[1],b[1]));
    assert.ok(sdks.length, "--mock requires an installed .NET 8 SDK");
    const [,sdkVersion,sdkBase] = sdks.at(-1);
    const sdk = path.join(sdkBase,sdkVersion);
    const dotnetRoot = path.dirname(sdkBase);
    const refs = path.join(dotnetRoot,"packs","Microsoft.NETCore.App.Ref");
    const refVersion = fs.readdirSync(refs).filter(v=>v.startsWith("8.0.")).sort(versionOrder).at(-1);
    assert.ok(refVersion, "Missing .NET 8 reference pack");
    const refDir = path.join(refs,refVersion,"ref","net8.0");
    const runtimeVersion = [...run(["--list-runtimes"],true).matchAll(/^Microsoft\.NETCore\.App (8\.0\.\S+) \[/gm)]
      .map(m=>m[1]).sort(versionOrder).at(-1);
    assert.ok(runtimeVersion, "Missing .NET 8 runtime");
    const newtonsoft = path.join(sdk,"Newtonsoft.Json.dll");
    assert.ok(fs.existsSync(newtonsoft), "Missing SDK Newtonsoft.Json.dll");
    const args = ["-nologo","-target:exe",'-out:"Mock.dll"',
      ...fs.readdirSync(refDir).filter(name=>name.endsWith(".dll")).map(name=>`-r:"${path.join(refDir,name)}"`),
      `-r:"${newtonsoft}"`, "-nowarn:CS1701", "SettingsLocale.cs", "Stubs.cs"];
    for (const group of ["Settings","UI"]) for (const locale of localeIds) {
      args.push(`-resource:"${path.join("Lang",group,locale+".json")}",RunwaySkylines.Lang.${group}.${locale}.json`);
    }
    fs.writeFileSync(path.join(tmp,"args.rsp"),args.join("\n"),"utf8");
    fs.copyFileSync(newtonsoft,path.join(tmp,"Newtonsoft.Json.dll"));
    fs.writeFileSync(path.join(tmp,"Mock.runtimeconfig.json"),JSON.stringify({
      runtimeOptions:{tfm:"net8.0",framework:{name:"Microsoft.NETCore.App",version:runtimeVersion}}
    }));
    run([path.join(sdk,"Roslyn","bincore","csc.dll"),"@args.rsp"]);
    run(["Mock.dll"]);
  } finally {
    fs.rmSync(tmp, {recursive:true, force:true});
  }
}
