import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { buttonClass, useToast } from '@/components/ui'

function CopyButton({ value, label }: { value: string; label: string }) {
  const toast = useToast()
  const [copied, setCopied] = useState(false)

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      toast.error(`Couldn't copy the ${label.toLowerCase()}. Select it and copy it manually.`)
    }
  }

  return (
    <button
      type="button"
      onClick={copy}
      aria-label={`Copy ${label.toLowerCase()}`}
      className={buttonClass('secondary', 'sm')}
    >
      {copied ? (
        <Check aria-hidden className="text-success size-4" />
      ) : (
        <Copy aria-hidden className="size-4" />
      )}
      {copied ? 'Copied' : 'Copy'}
    </button>
  )
}

/** A labelled credential (sign-in name or temporary password) with a copy button. */
export function CredentialRow({ label, value }: { label: string; value: string }) {
  return (
    <div className="border-line bg-bg flex flex-col gap-2 rounded-lg border p-4 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0">
        <dt className="text-muted text-xs tracking-wide uppercase">{label}</dt>
        <dd className="text-fg mt-1 font-mono text-base break-all">{value}</dd>
      </div>
      <CopyButton value={value} label={label} />
    </div>
  )
}
