const ONES = [
  "",
  "One",
  "Two",
  "Three",
  "Four",
  "Five",
  "Six",
  "Seven",
  "Eight",
  "Nine",
  "Ten",
  "Eleven",
  "Twelve",
  "Thirteen",
  "Fourteen",
  "Fifteen",
  "Sixteen",
  "Seventeen",
  "Eighteen",
  "Nineteen",
]

const TENS = [
  "",
  "",
  "Twenty",
  "Thirty",
  "Forty",
  "Fifty",
  "Sixty",
  "Seventy",
  "Eighty",
  "Ninety",
]

function convertUnderThousand(n: number): string {
  const parts: string[] = []
  if (n >= 100) {
    parts.push(`${ONES[Math.floor(n / 100)]} Hundred`)
    n %= 100
  }
  if (n >= 20) {
    const onesPart = n % 10 !== 0 ? ` ${ONES[n % 10]}` : ""
    parts.push(`${TENS[Math.floor(n / 10)]}${onesPart}`)
  } else if (n > 0) {
    parts.push(ONES[n])
  }
  return parts.join(" ").trim()
}

function integerToPakistaniWords(value: number): string {
  if (value === 0) return "Zero"

  const parts: string[] = []
  let remaining = value

  if (remaining >= 10_000_000) {
    const crores = Math.floor(remaining / 10_000_000)
    parts.push(`${integerToPakistaniWords(crores)} Crore`)
    remaining %= 10_000_000
  }

  if (remaining >= 100_000) {
    const lakhs = Math.floor(remaining / 100_000)
    parts.push(`${convertUnderThousand(lakhs)} Lakh`)
    remaining %= 100_000
  }

  if (remaining >= 1_000) {
    const thousands = Math.floor(remaining / 1_000)
    parts.push(`${convertUnderThousand(thousands)} Thousand`)
    remaining %= 1_000
  }

  if (remaining > 0) {
    parts.push(convertUnderThousand(remaining))
  }

  return parts.join(" ").trim()
}

/**
 * Converts a numeric PKR amount into words using the Pakistani numbering system
 * (Thousand, Lakh, Crore), ending in "Rupees Only" and including paisa if present.
 */
export function amountToWordsPKR(amount: number): string {
  if (!Number.isFinite(amount)) return "Zero Rupees Only"

  const abs = Math.abs(amount)
  const totalPaisa = Math.round(abs * 100)
  const rupees = Math.floor(totalPaisa / 100)
  const paisa = totalPaisa % 100

  const rupeeWords = integerToPakistaniWords(rupees)
  const prefix = amount < 0 ? "Minus " : ""

  if (paisa > 0) {
    const paisaWords = convertUnderThousand(paisa)
    return `${prefix}${rupeeWords} Rupees and ${paisaWords} Paisa Only`
  }

  return `${prefix}${rupeeWords} Rupees Only`
}

export function sanitizePrintText(value?: string | null, isAddress = false): string {
  const trimmed = value?.trim() ?? ""
  if (!trimmed) return "-"
  if (isAddress && trimmed === "0") return "-"
  return trimmed
}

export interface PrintableOrderItem {
  quantity: number
  unitPrice: number
}

export function computeOrderTotals(
  items: PrintableOrderItem[],
  discountAmount = 0,
  taxAmount = 0
) {
  const subTotal = items.reduce((sum, item) => sum + item.quantity * item.unitPrice, 0)
  const discount = Number(discountAmount) || 0
  const tax = Number(taxAmount) || 0
  const netAmount = subTotal - discount + tax
  return {
    subTotal,
    discount,
    tax,
    netAmount,
  }
}
