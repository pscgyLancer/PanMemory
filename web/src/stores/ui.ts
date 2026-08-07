import { create } from 'zustand'
import { persist } from 'zustand/middleware'

interface UiState {
  hideAmounts: boolean
  toggleHideAmounts: () => void
}

export const useUiStore = create<UiState>()(
  persist(
    (set) => ({
      hideAmounts: false,
      toggleHideAmounts: () => set((s) => ({ hideAmounts: !s.hideAmounts })),
    }),
    { name: 'panmemory-ui' },
  ),
)
