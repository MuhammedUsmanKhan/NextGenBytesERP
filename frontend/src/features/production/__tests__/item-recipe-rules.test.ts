import { describe, expect, it } from "@jest/globals"
import {
  classifyRecipeProductType,
  isAllowedRecipeIngredient,
} from "@/types/item-recipe.types"
import {
  formatDecimalString,
  hasAtMostDecimalPlacesStr,
} from "@/lib/number-format"

describe("Item Recipe ProductType Rules", () => {
  it("classifies product types using type code and name, not product code prefix", () => {
    expect(classifyRecipeProductType("FIN", "Finished Goods")).toBe("finished")
    expect(classifyRecipeProductType("SEMI", "Semi Finished")).toBe("semi")
    expect(classifyRecipeProductType("RAW", "Raw Material")).toBe("raw")
    expect(classifyRecipeProductType("PACK", "Packing Material")).toBe("packing")
    expect(classifyRecipeProductType("", "Semi-Finished Component")).toBe("semi")
  })

  it("allows Semi Finished, Raw Material, and Packing Material for Finished Goods recipes", () => {
    expect(isAllowedRecipeIngredient("FIN", "Finished Goods", "SEMI", "Semi Finished")).toBe(true)
    expect(isAllowedRecipeIngredient("FIN", "Finished Goods", "RAW", "Raw Material")).toBe(true)
    expect(isAllowedRecipeIngredient("FIN", "Finished Goods", "PACK", "Packing Material")).toBe(true)
    expect(isAllowedRecipeIngredient("FIN", "Finished Goods", "FIN", "Finished Goods")).toBe(false)
  })

  it("allows only Raw Material and Packing Material for Semi Finished recipes", () => {
    expect(isAllowedRecipeIngredient("SEMI", "Semi Finished", "RAW", "Raw Material")).toBe(true)
    expect(isAllowedRecipeIngredient("SEMI", "Semi Finished", "PACK", "Packing Material")).toBe(true)
    expect(isAllowedRecipeIngredient("SEMI", "Semi Finished", "SEMI", "Semi Finished")).toBe(false)
    expect(isAllowedRecipeIngredient("SEMI", "Semi Finished", "FIN", "Finished Goods")).toBe(false)
  })
})

describe("Item Recipe 15-Decimal String Precision Helpers", () => {
  it("validates at most 15 decimal places on strings without float truncation", () => {
    expect(hasAtMostDecimalPlacesStr("1234.123456789012345", 15)).toBe(true)
    expect(hasAtMostDecimalPlacesStr("12.123456789012345", 15)).toBe(true)
    expect(hasAtMostDecimalPlacesStr("100", 15)).toBe(true)
    expect(hasAtMostDecimalPlacesStr("1.1234567890123456", 15)).toBe(false)
    expect(hasAtMostDecimalPlacesStr("abc", 15)).toBe(false)
  })

  it("formats 15-decimal strings with large integer parts without precision loss", () => {
    expect(formatDecimalString("1234.123456789012345", 15)).toBe("1,234.123456789012345")
    expect(formatDecimalString("12.123456789012345", 15)).toBe("12.123456789012345")
    expect(formatDecimalString("0.00012500", 15)).toBe("0.000125")
    expect(formatDecimalString("0.00", 15)).toBe("0")
    expect(formatDecimalString("1000000", 15)).toBe("1,000,000")
  })
})
