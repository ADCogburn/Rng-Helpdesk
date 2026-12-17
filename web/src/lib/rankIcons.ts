import {
  Anchor,
  Award,
  Axe,
  Bird,
  Coins,
  Compass,
  Crown,
  Feather,
  Flame,
  Gem,
  Hammer,
  Heart,
  Leaf,
  type LucideIcon,
  Medal,
  Moon,
  Pickaxe,
  Shield,
  ShieldCheck,
  Skull,
  Snowflake,
  Star,
  Sun,
  Sword,
  Swords,
  Target,
  Trophy,
  Wand2,
  Zap,
} from 'lucide-react'

/**
 * The preset icons a point rank can use, by lucide name. Mirrors `RankIcons.All` in
 * RngHelpdesk.Contracts; keep the two in sync. No icon means the default gem.
 */
export const RANK_ICONS = {
  Gem,
  Sword,
  Swords,
  Shield,
  ShieldCheck,
  Crown,
  Pickaxe,
  Axe,
  Hammer,
  Flame,
  Skull,
  Star,
  Trophy,
  Medal,
  Award,
  Zap,
  Heart,
  Leaf,
  Anchor,
  Compass,
  Feather,
  Moon,
  Sun,
  Snowflake,
  Bird,
  Target,
  Wand2,
  Coins,
} satisfies Record<string, LucideIcon>

export type RankIconName = keyof typeof RANK_ICONS

export const RANK_ICON_NAMES = Object.keys(RANK_ICONS) as RankIconName[]

/** Whether a stored icon name is one of the presets. */
export function isPresetIcon(name: string | null | undefined): name is RankIconName {
  return !!name && Object.hasOwn(RANK_ICONS, name)
}

/** The preset for a stored icon name; unknown or missing names fall back to the gem. */
export function presetIcon(name: string | null | undefined): LucideIcon {
  return isPresetIcon(name) ? RANK_ICONS[name] : Gem
}
