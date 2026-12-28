export const MAX_QUANTITY_DECIMAL_PLACES = 15
export const MIN_POSITIVE_QUANTITY = 0.000000000000001

/**
 * Checks whether a numeric value has at most `maxDecimals` digits after the decimal point.
 * Handles scientific notation produced by very small numbers (e.g. 1e-15).
 */
export function hasAtMostDecimalPlaces(
  value: number,
  maxDecimals: number = MAX_QUANTITY_DECIMAL_PLACES
): boolean {
  if (!Number.isFinite(value)) return false
  const str = String(value)
  const expIndex = str.indexOf("e-")
  if (expIndex !== -1) {
    const exp = Number(str.slice(expIndex + 2))
    const mantissa = str.slice(0, expIndex).replace(".", "").replace(/0+$/, "")
    const mantissaFrac = Math.max(0, mantissa.length - 1)
    return exp + mantissaFrac <= maxDecimals
  }
  const dotIndex = str.indexOf(".")
  if (dotIndex === -1) return true
  return str.length - dotIndex - 1 <= maxDecimals
}

export function formatDecimalQuantity(
  value: number,
  maxDecimals: number = MAX_QUANTITY_DECIMAL_PLACES
): string {
  return new Intl.NumberFormat("en-US", {
    minimumFractionDigits: 0,
    maximumFractionDigits: maxDecimals,
  }).format(value)
}

/**
 * String-safe check for at most `maxDecimals` fractional digits without float conversion.
 */
export function hasAtMostDecimalPlacesStr(
  value: string,
  maxDecimals: number = MAX_QUANTITY_DECIMAL_PLACES
): boolean {
  const trimmed = value.trim()
  if (!/^-?\d+(\.\d+)?$/.test(trimmed)) return false
  const dotIndex = trimmed.indexOf(".")
  if (dotIndex === -1) return true
  return trimmed.length - dotIndex - 1 <= maxDecimals
}

/**
 * String-safe decimal formatter that preserves exact 15-decimal precision even for large integers.
 */
export function formatDecimalString(
  value: string | number,
  maxDecimals: number = MAX_QUANTITY_DECIMAL_PLACES
): string {
  if (typeof value === "number") {
    if (!Number.isFinite(value)) return "0"
    return formatDecimalQuantity(value, maxDecimals)
  }

  const trimmed = value.trim()
  if (!trimmed) return "0"

  if (!/^-?\d+(\.\d+)?$/.test(trimmed)) {
    const parsed = Number(trimmed)
    return Number.isFinite(parsed) ? formatDecimalQuantity(parsed, maxDecimals) : trimmed
  }

  const isNegative = trimmed.startsWith("-")
  const unsigned = isNegative ? trimmed.slice(1) : trimmed
  const [rawInt, rawFrac = ""] = unsigned.split(".")

  const normalizedInt = rawInt.replace(/^0+(?=\d)/, "") || "0"
  const formattedInt = normalizedInt.replace(/\B(?=(\d{3})+(?!\d))/g, ",")
  const trimmedFrac = rawFrac.slice(0, maxDecimals).replace(/0+$/, "")
  const sign = isNegative && (normalizedInt !== "0" || trimmedFrac.length > 0) ? "-" : ""

  return trimmedFrac.length > 0 ? `${sign}${formattedInt}.${trimmedFrac}` : `${sign}${formattedInt}`
}
