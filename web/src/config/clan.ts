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
      title: 'Run /apply',
      body: 'Type /apply in any channel of the server to open the application form.',
    },
    {
      title: 'Fill in the form',
      body: 'Tell us your RuneScape names, your favorite boss, what you are into and how you found us.',
    },
    {
      title: 'Admins review it',
      body: 'Your application goes to a private channel where our admins look it over.',
    },
    {
      title: 'Get your answer',
      body: 'The bot sends you a DM with the result. Welcome aboard, and start earning points!',
    },
  ],
} as const
