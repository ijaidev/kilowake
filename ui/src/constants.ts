/**
 * Centralized UI copy & Liquid Glass tooltips (DRY single source of truth shared across pages).
 */
export const TOOLTIPS = {
  autoSleep: {
    title: 'Auto-Sleep on Low Battery (Top Priority)',
    content:
      'Highest-priority automation rule. Enters true Modern Standby (S0) when unplugged at or below your threshold, overriding Keep Awake on Battery so your laptop stays safe and wakes on AC.',
  },
  wakeOnAc: {
    title: 'Wake on Charger Reconnect',
    content:
      'Arms Windows Kernel-Power Event 105 (AC Online) to automatically wake your laptop from Modern Standby when AC returns so running apps continue seamlessly.',
  },
  onlyWakeAuto: {
    title: 'Ignore Manual Sleep on AC (Default ON)',
    content:
      'When ON, plugging in AC only wakes the laptop if PowerGuard\'s low-battery Auto-Sleep put it to sleep. Manual sleep (Start Menu, lid close, power button, or Sleep Now) stays asleep while charging.',
  },
  keepAwakeAc: {
    title: 'Keep Awake on AC',
    content:
      'Holds a temporary Windows kernel PowerRequest while plugged in without modifying your saved Windows Power Controls. Automatically switches behavior when power transitions between AC and Battery.',
  },
  keepAwakeBattery: {
    title: 'Keep Awake on Battery (Modern Standby Safe)',
    content:
      'Keeps your laptop awake on battery without editing Windows\' sleep timeouts, and ALWAYS yields to Auto-Sleep at your battery threshold. In Background mode on battery, this will NOT turn off the screen (Modern Standby would force sleep) — instead it dims brightness to 0% after your Windows "On Battery → Display Off" duration and hands off cleanly to screen-off when AC returns.',
  },
  keepAwakeMode: {
    title: 'Screen + CPU vs Background',
    content:
      'Screen + CPU keeps both display and apps awake normally on AC and Battery. Background turns off the hardware screen on AC while apps run; on Battery (when enabled), it will NOT turn off the screen — instead it dims brightness to 0% after your On Battery Display Off timeout to block Modern Standby sleep while saving maximum power.',
  },
  autoDimKeyboard: {
    title: 'Auto-Off Keyboard Backlight',
    content:
      'Automatically turns off your keyboard backlight whenever the screen turns off (on AC or Battery) or dims in Battery Background mode, and restores your exact previous brightness level when you wake or touch the laptop. Uses Windows HID LampArray when available, with automatic OEM ACPI fallback.',
  },
  wakeLock: {
    title: 'Require Password on Wakeup',
    content:
      'Controls whether Windows locks the screen after sleep (syncs CONSOLELOCK and Modern Standby lock delay). Turn OFF for hands-free auto-resume when AC returns.',
  },
} as const;
