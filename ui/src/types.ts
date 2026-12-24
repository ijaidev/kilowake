export type BackdropStyle = 'Acrylic' | 'Mica' | 'Solid';
export type PageId = 'overview' | 'automation' | 'power' | 'health' | 'history';
export type LogFilter = 'All' | 'Outages' | 'Power' | 'Config';

export interface BatteryTelemetry {
  IsOnAC: boolean;
  IsUnplugged: boolean;
  HasBattery: boolean;
  Charging: boolean;
  Discharging: boolean;
  Percent: number;
  ExactPercent: number;
  MaxCapacityMwh: number;
  RemainingCapacityMwh: number;
  RateMw: number;
  Watts: number;
  EstimatedSeconds: number;
  MinutesToThreshold: number;
  StatusLabel: string;
}

export interface BatteryHardwareInfo {
  Available: boolean;
  DesignedCapacityMwh: number;
  FullChargedCapacityMwh: number;
  HealthPercent: number;
  WearPercent: number;
  CycleCount: number;
  VoltageMv: number;
  Chemistry: string;
  DeviceName: string;
  Manufacturer: string;
}

export interface AppConfig {
  AutoSleepEnabled: boolean;
  BatteryThresholdPercent: number;
  GracePeriodSeconds: number;
  PostWakeCooldownSeconds: number;
  AutoWakeEnabled: boolean;
  OnlyWakeIfSleptByScript: boolean;
  KeepAwakeOnAC: boolean;
  KeepAwakeOnBattery: boolean;
  AutoDimKeyboardBacklight: boolean;
  KeepAwakeMode: 'Display' | 'Execution';
  BackdropStyle: BackdropStyle;
  NotifyBeforeSleep: boolean;
  PostWakeCommand: string;
  EnableLogging: boolean;
}

export interface WindowsPowerSettings {
  PowerMode: number;
  LidActionAc: number;
  LidActionDc: number;
  PowerButtonAc: number;
  PowerButtonDc: number;
  DisplayTimeoutAcMin: number;
  DisplayTimeoutAcSec?: number;
  DisplayTimeoutDcMin: number;
  DisplayTimeoutDcSec?: number;
  SleepTimeoutAcMin: number;
  SleepTimeoutDcMin: number;
  HibernateTimeoutDcMin: number;
  AcUnattendedSleepSec: number;
  CriticalBatteryPercentDc: number;
  CriticalBatteryActionDc: number;
  LowBatteryPercentDc: number;
  RequirePasswordOnWake: boolean;
}

export interface SystemHealthReport {
  IsModernStandby: boolean;
  WakeTaskEnabled: boolean;
  StartupTaskEnabled: boolean;
  BatteryHibernateMinutes: number;
  AcUnattendedSleepSeconds: number;
  RequirePasswordOnWake: boolean;
}

export interface SleepSessionRecord {
  SleepTimeIso: string;
  WakeTimeIso: string;
  SleepBatteryPercent: number;
  WakeBatteryPercent: number;
  DurationSeconds: number;
  AutoWokeOnAC: boolean;
}

export interface DaemonState {
  telemetry: BatteryTelemetry;
  hardware: BatteryHardwareInfo;
  config: AppConfig;
  windowsSettings: WindowsPowerSettings;
  health: SystemHealthReport;
  statusText: string;
  statusTone: 'green' | 'cyan' | 'amber' | 'rose' | 'neutral';
  activePowerRequestMode: string;
  keyboardBacklightSupported?: boolean;
  graceCountdown: number;
  testSleepCountdown: number;
  snoozeRemainingMin: number;
  cooldownRemainingSec: number;
  lidOpen: boolean;
  energySaverOn: boolean;
  daemonRamMb: number;
  batteryHistory: number[];
  sessions: SleepSessionRecord[];
}

export interface SimpleResponse {
  ok: boolean;
  message?: string;
  actual?: boolean;
}

declare global {
  interface Window {
    __PG_BRIDGE__?: {
      url: string;
      token: string;
      backdrop: BackdropStyle;
    };
    chrome?: {
      webview?: {
        postMessage: (msg: unknown) => void;
      };
    };
  }
}
