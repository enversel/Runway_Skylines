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
export const tracers$ = bindValue<string>(group, "Tracers", "");
export const place = () => trigger(group, "Place");
export const reposition = () => trigger(group, "Reposition");
export const startFlight = () => trigger(group, "StartFlight");
