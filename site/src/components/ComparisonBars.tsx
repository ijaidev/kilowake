import { motion } from 'motion/react';

export default function ComparisonBars() {
  return (
    <div className="space-y-6">
      <div>
        <div className="flex items-baseline justify-between text-xs">
          <span className="font-medium text-zinc-100">KiloWake Setup</span>
          <span className="tabular font-mono text-emerald-300">0.61 MB</span>
        </div>
        <div className="mt-2.5 h-2 w-full overflow-hidden rounded-full bg-white/[0.06]">
          <motion.div
            initial={{ width: 0 }}
            whileInView={{ width: '10px' }}
            viewport={{ once: true, amount: 0.6 }}
            transition={{ duration: 0.7, ease: [0.16, 1, 0.3, 1] }}
            className="h-full rounded-full bg-emerald-400 shadow-[0_0_18px_rgba(52,211,153,0.85)]"
          />
        </div>
      </div>

      <div>
        <div className="flex items-baseline justify-between text-xs">
          <span className="text-zinc-500">Typical Electron Utility</span>
          <span className="tabular font-mono text-zinc-500">~200 MB</span>
        </div>
        <div className="mt-2.5 h-2 w-full overflow-hidden rounded-full bg-white/[0.06]">
          <motion.div
            initial={{ width: 0 }}
            whileInView={{ width: '100%' }}
            viewport={{ once: true, amount: 0.6 }}
            transition={{ duration: 1.0, delay: 0.12, ease: [0.16, 1, 0.3, 1] }}
            className="h-full rounded-full bg-zinc-700/65"
          />
        </div>
      </div>
    </div>
  );
}
