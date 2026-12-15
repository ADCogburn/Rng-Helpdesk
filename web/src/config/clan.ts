// Clan identity. Placeholder copy -- fill in before launch.
export const clan = {
  name: 'RNG',
  tagline:
    'An Old School RuneScape clan built on good company, spooning and grinding together, and a little luck.',
  discordInviteUrl: 'https://discord.gg/h7BpeRUkF',
  about: {
    heading: 'About the clan',
    intro:
      'We are a friendly Old School RuneScape community. Whether you are chasing your first raid or your hundredth, hunting your first pet or 1000th clog, this is the place for you.',
    features: [
      {
        icon: 'users',
        title: 'Friendly community',
        body: 'New and veteran players alike. Ask questions, find a team, share the drops.',
      },
      {
        icon: 'swords',
        title: 'Regular events',
        body: 'Bossing nights, skilling competitions and clan-wide challenges.',
      },
      {
        icon: 'trophy',
        title: 'Earn your rank',
        body: 'Clan points for participation climb a 12-tier ladder from Bronze to Dragonstone.',
      },
      {
        icon: 'heart',
        title: 'Zero pressure',
        body: 'Play at your own pace. We value people over grind.',
      },
    ],
  },
  joinSteps: [
    {
      title: 'Join our Discord',
      body: 'Use the invite link and say hello in the welcome channel.',
    },
    {
      title: 'Share your RSN',
      body: 'Tell an admin your RuneScape name so we can link your account.',
    },
    { title: 'Start earning points', body: 'Take part in events and watch your rank climb.' },
  ],
} as const
