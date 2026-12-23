// Only the game-supplied API surface used by this prototype is declared here.
declare module "cs2/modding" {
  import { ComponentType } from "react";
  export type ModRegistrar = (registry: {
    append(slot: "GameTopLeft" | "Game", component: ComponentType<{}>): void;
  }) => void;
}
declare module "cs2/api" {
  export interface ValueBinding<T> { readonly value: T }
  export function bindValue<T>(group: string, name: string, fallback?: T): ValueBinding<T>;
  export function useValue<T>(binding: ValueBinding<T>): T;
  export function trigger(group: string, name: string): void;
}
declare module "cs2/l10n" {
  export interface Localization {
    translate(id: string, fallback?: string | null): string | null;
  }
  export function useLocalization(): Localization;
}
declare module "cs2/ui" {
  export const FloatingButton: (props: {
    src: string;
    selected?: boolean;
    tooltipLabel?: string;
    onSelect: () => void;
    style?: import("react").CSSProperties;
  }) => JSX.Element;
}
declare module "*.module.css" {
  const classes: Record<string, string>;
  export default classes;
}
