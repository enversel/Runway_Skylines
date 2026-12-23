import { bindValue, trigger } from "cs2/api";

const group = "RunwaySkylines";
export const menuOpen$ = bindValue<boolean>(group, "MenuOpen", false);
export const toggleMenu = () => trigger(group, "ToggleMenu");
export const closeMenu = () => trigger(group, "CloseMenu");
export enum Stage { Closed, Preview, Placed, Flying }
export const stage$ = bindValue<Stage>(group, "Stage", Stage.Closed);
export const instruments$ = bindValue<string>(group, "Instruments", "");
export const notice$ = bindValue<string>(group, "Notice", "");
export const aimX$ = bindValue<number>(group, "AimX", 0);
export const aimY$ = bindValue<number>(group, "AimY", 0);
export const noseX$ = bindValue<number>(group, "NoseX", -1);
export const noseY$ = bindValue<number>(group, "NoseY", -1);
export const tracers$ = bindValue<string>(group, "Tracers", "");
export const flightHint$ = bindValue<string>(group, "FlightHint", "W/S\nT/G\nQ/E\nA/D\nF\nL\nP");
export const takeoffHint$ = bindValue<string>(group, "TakeoffHint", "W\nT\nS");
export const rotationKeys$ = bindValue<string>(group, "RotationKeys", "Q/E");
export const place = () => trigger(group, "Place");
export const reposition = () => trigger(group, "Reposition");
export const startFlight = () => trigger(group, "StartFlight");

export const cityUI$ = bindValue(group, "CityUI", true);
export const hints$ = bindValue(group, "Hints", true);
export const feet$ = bindValue(group, "Feet", false);
export const exitPending$ = bindValue(group, "ExitPending", false);
export const bank$ = bindValue(group, "Bank", 0);
export const toggleCityUI = () => trigger(group, "ToggleCityUI");
export const toggleHints = () => trigger(group, "ToggleHints");
export const useFeetUnit = () => trigger(group, "UseFeet");
export const useMeterUnit = () => trigger(group, "UseMeters");

export enum BailPhase { Seated, Freefall, Parachute, Landed }
export const bailPhase$ = bindValue<BailPhase>(group, "BailPhase", BailPhase.Seated);
export const bailProgress$ = bindValue<number>(group, "BailProgress", 0);
export const bailAltitude$ = bindValue<number>(group, "BailAltitude", 0);
export const bailThirdPerson$ = bindValue<boolean>(group, "BailThirdPerson", true);

export const gamepadActive$ = bindValue(group, "GamepadActive", false);
export const padX$ = bindValue(group, "PadX", -1);
export const padY$ = bindValue(group, "PadY", -1);
export const padHint$ = bindValue(group, "PadHint", "LB/RB\nRT/LT\nD↑\nD↓\nY\nRT\nnormal");
