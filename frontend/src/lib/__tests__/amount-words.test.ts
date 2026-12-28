import { describe, expect, it } from "@jest/globals"
import {
  amountToWordsPKR,
  computeOrderTotals,
  sanitizePrintText,
} from "@/lib/amount-words"

describe("Pakistani Amount in Words & Print Helpers", () => {
  it("converts 1,500,000.00 to 'Fifteen Lakh Rupees Only'", () => {
    expect(amountToWordsPKR(1500000)).toBe("Fifteen Lakh Rupees Only")
    expect(amountToWordsPKR(1500000.0)).toBe("Fifteen Lakh Rupees Only")
  })

  it("handles paisa, crore, thousand, and zero correctly", () => {
    expect(amountToWordsPKR(0)).toBe("Zero Rupees Only")
    expect(amountToWordsPKR(1500000.5)).toBe("Fifteen Lakh Rupees and Fifty Paisa Only")
    expect(amountToWordsPKR(10000000)).toBe("One Crore Rupees Only")
    expect(amountToWordsPKR(2543210.05)).toBe(
      "Twenty Five Lakh Forty Three Thousand Two Hundred Ten Rupees and Five Paisa Only"
    )
  })

  it("sanitizes missing fields and prevents '0' for missing address", () => {
    expect(sanitizePrintText(null, true)).toBe("-")
    expect(sanitizePrintText("", true)).toBe("-")
    expect(sanitizePrintText("0", true)).toBe("-")
    expect(sanitizePrintText("0", false)).toBe("0")
    expect(sanitizePrintText("  Plot 12, SITE Karachi  ", true)).toBe("Plot 12, SITE Karachi")
  })

  it("computes line totals, subtotal, and net amount for 1 item and 45 items", () => {
    const single = computeOrderTotals([{ quantity: 300000, unitPrice: 5 }], 0, 0)
    expect(single.subTotal).toBe(1500000)
    expect(single.netAmount).toBe(1500000)
    expect(amountToWordsPKR(single.netAmount)).toBe("Fifteen Lakh Rupees Only")

    const manyItems = Array.from({ length: 45 }, (_, idx) => ({
      quantity: 100,
      unitPrice: idx + 1,
    }))
    const multi = computeOrderTotals(manyItems, 500, 150)
    // sum(1..45) = 1035 * 100 = 103,500
    expect(multi.subTotal).toBe(103500)
    expect(multi.netAmount).toBe(103150)
    expect(amountToWordsPKR(multi.netAmount)).toBe(
      "One Lakh Three Thousand One Hundred Fifty Rupees Only"
    )
  })
})
