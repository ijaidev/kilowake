import { useState } from 'react';
import { Check, Copy } from 'lucide-react';

export default function CopyCliPill({ command }: { command: string }) {
  const [copied, setCopied] = useState(false);

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(command);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      // Fallback for non-HTTPS clipboard contexts
      const ta = document.createElement('textarea');
      ta.value = command;
      ta.style.position = 'fixed';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.select();
      document.execCommand('copy');
      document.body.removeChild(ta);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    }
  };

  return (
    <button
      type="button"
      onClick={handleCopy}
      className="group mx-auto mt-10 inline-flex cursor-pointer items-center gap-3 rounded-full border border-white/[0.09] bg-white/[0.03] py-2.5 pr-4 pl-5 font-mono text-xs text-zinc-300 transition hover:border-white/20 hover:bg-white/[0.06] hover:text-white active:scale-[0.985]"
      aria-label="Copy silent install command"
    >
      <span className="text-zinc-600 select-none">$</span>
      <span>{command}</span>
      <span
        className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[10px] transition ${
          copied
            ? 'border-emerald-400/35 bg-emerald-400/15 text-emerald-300'
            : 'border-white/10 bg-white/[0.04] text-zinc-400 group-hover:border-white/20 group-hover:text-zinc-200'
        }`}
      >
        {copied ? (
          <>
            <Check className="h-3 w-3" /> Copied
          </>
        ) : (
          <>
            <Copy className="h-3 w-3" /> Copy
          </>
        )}
      </span>
    </button>
  );
}
