import { useState } from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { MultiSelect } from './MultiSelect'

const options = ['Farming', 'Firemaking', 'Fishing', 'Fletching', 'Magic']

function Harness({ initial = [], disabled }: { initial?: string[]; disabled?: boolean }) {
  const [v, setV] = useState(initial)
  return <MultiSelect value={v} options={options} onChange={setV} disabled={disabled} />
}

describe('MultiSelect', () => {
  it('filters case-insensitively and hides picked entries', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.type(screen.getByRole('combobox'), 'f')
    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Farming',
      'Firemaking',
      'Fishing',
      'Fletching',
    ])
    await user.click(screen.getByRole('option', { name: 'Fishing' }))
    await user.type(screen.getByRole('combobox'), 'fi')
    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual(['Firemaking'])
    expect(screen.getByRole('button', { name: 'Remove Fishing' })).toBeInTheDocument()
  })

  it('picks with arrows and Enter, removes with Backspace and the pill button', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.type(screen.getByRole('combobox'), 'f{ArrowDown}{Enter}')
    expect(screen.getByRole('button', { name: 'Remove Firemaking' })).toBeInTheDocument()
    await user.type(screen.getByRole('combobox'), 'mag{Enter}')
    expect(screen.getByRole('button', { name: 'Remove Magic' })).toBeInTheDocument()
    await user.type(screen.getByRole('combobox'), '{Backspace}')
    expect(screen.queryByRole('button', { name: 'Remove Magic' })).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Remove Firemaking' }))
    expect(screen.queryByRole('button', { name: /Remove/ })).toBeNull()
  })

  it('shows entries outside the list and locks when disabled', () => {
    render(<Harness initial={['Old Boss']} disabled />)
    expect(screen.getByText('Old Boss')).toBeInTheDocument()
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.queryByRole('combobox')).toBeNull()
  })
})
