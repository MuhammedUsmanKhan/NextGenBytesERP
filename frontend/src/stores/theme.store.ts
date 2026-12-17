import { create } from "zustand"

export type ThemeMode = "dark" | "light"

interface ThemeState {
  theme: ThemeMode
  setTheme: (theme: ThemeMode) => void
  toggleTheme: () => void
}

function getInitialTheme(): ThemeMode {
  if (typeof window === "undefined") return "dark"
  const saved = window.localStorage.getItem("ngb-theme")
  if (saved === "light" || saved === "dark") return saved
  return "dark"
}

function applyThemeToDom(theme: ThemeMode) {
  if (typeof document === "undefined") return
  const root = document.documentElement
  if (theme === "dark") {
    root.classList.add("dark")
    root.style.colorScheme = "dark"
  } else {
    root.classList.remove("dark")
    root.style.colorScheme = "light"
  }
}

const initialTheme = getInitialTheme()
applyThemeToDom(initialTheme)

export const useThemeStore = create<ThemeState>((set, get) => ({
  theme: initialTheme,
  setTheme: (theme) => {
    window.localStorage.setItem("ngb-theme", theme)
    applyThemeToDom(theme)
    set({ theme })
  },
  toggleTheme: () => {
    const next: ThemeMode = get().theme === "dark" ? "light" : "dark"
    window.localStorage.setItem("ngb-theme", next)
    applyThemeToDom(next)
    set({ theme: next })
  },
}))
