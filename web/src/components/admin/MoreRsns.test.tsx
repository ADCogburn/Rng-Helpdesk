import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { MoreRsns } from './MoreRsns'

describe('MoreRsns', () => {
  it('lists the other RSNs of a member with three RSNs and is keyboard focusable', async () => {
    render(<MoreRsns rsns={['Proto 2', 'Proto 3']} />)
    const trigger = screen.getByText('+2 more')
    await userEvent.tab()
    expect(trigger).toHaveFocus()
    const tip = screen.getByRole('tooltip', { hidden: true })
    expect(trigger).toHaveAttribute('aria-describedby', tip.id)
    expect(Array.from(tip.querySelectorAll('li')).map((l) => l.textContent)).toEqual([
      'Proto 2',
      'Proto 3',
    ])
  })

  it('renders nothing without other RSNs', () => {
    const { container } = render(<MoreRsns rsns={[]} />)
    expect(container).toBeEmptyDOMElement()
  })
})
