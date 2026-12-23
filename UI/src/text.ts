import { bindValue, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import english from "../../Lang/UI/en-US.json";

const activeLocale$ = bindValue<string>("app", "activeLocale", "en-US");
type Key = keyof typeof english;
const commaDecimal = /^(de|es|fr|pl|pt|ru)(-|$)/i;
const formatters = new Map<string, Intl.NumberFormat | null>();

// Cohtml does not guarantee complete Intl locale data. Like Metro Studio,
// fall back to the expected decimal separator instead of exposing a raw key.
function formatNumber(value: number, locale: string, digits?: number) {
  const id = locale + ":" + (digits ?? "auto");
  let formatter = formatters.get(id);
  if (formatter === undefined) {
    try {
      formatter = Intl.NumberFormat.supportedLocalesOf([locale]).length > 0
        ? new Intl.NumberFormat(locale, {
            useGrouping: false, minimumFractionDigits: digits ?? 0,
            maximumFractionDigits: digits ?? 3
          }) : null;
    } catch { formatter = null; }
    formatters.set(id, formatter);
  }
  if (formatter) return formatter.format(value);
  const plain = digits === undefined ? String(value) : value.toFixed(digits);
  return commaDecimal.test(locale) ? plain.replace(".", ",") : plain;
}

export function useText() {
  const { translate } = useLocalization();
  const locale = useValue(activeLocale$) || "en-US";
  const number = (value: number, digits?: number) => formatNumber(value, locale, digits);
  const t = (key: Key, ...args: (string | number)[]) => {
    const id = "RunwaySkylines." + key;
    const translated = translate(id, english[key]);
    const format = translated && translated !== id ? translated : english[key];
    return format.replace(/\{(\d+)\}/g, (placeholder, index) => {
      const value = args[Number(index)];
      return typeof value === "number" ? number(value) : value ?? placeholder;
    });
  };
  return { t, number };
}
