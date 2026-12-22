import { bindValue, trigger } from "cs2/api";

const group = "RunwaySkylines";
export const menuOpen$ = bindValue<boolean>(group, "MenuOpen", false);
export const toggleMenu = () => trigger(group, "ToggleMenu");
export const closeMenu = () => trigger(group, "CloseMenu");
