import type { ModRegistrar } from "cs2/modding";
import { RunwayLauncher, RunwayMenu } from "./menu";

const register: ModRegistrar = (registry) => {
  registry.append("GameTopLeft", RunwayLauncher);
  registry.append("Game", RunwayMenu);
};

export default register;
export const hasCSS = true;
