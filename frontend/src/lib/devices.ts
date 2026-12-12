export type DeviceKind =
  | "headphones"
  | "earbuds"
  | "speaker"
  | "mouse"
  | "keyboard"
  | "gamepad"
  | "pen"
  | "phone"
  | "watch"
  | "unknown";

/** connected · paired (in range, ready) · offline (paired, out of range) · nearby (found, not paired) */
export type DeviceStatus = "connected" | "paired" | "offline" | "nearby";

export type Battery =
  | { kind: "single"; level: number }
  | { kind: "buds"; left: number; right: number; case: number };

export interface Device {
  id: string;
  nativeId?: string;
  name: string;
  kind: DeviceKind;
  status: DeviceStatus;
  battery: Battery | null;
  lastActive: string;
  address: string;
  vendor: string;
  btVersion: string;
  profiles: string[];
  codec: string | null;
  rssi: number | null;
  pairedAt: string | null;
  autoConnect: boolean;
}

export type Tab = "all" | "connected" | "paired" | "nearby";
export type TypeGroup = "all" | "audio" | "input" | "other";

export const KIND_LABEL: Record<DeviceKind, string> = {
  headphones: "Наушники",
  earbuds: "Беспроводные наушники",
  speaker: "Колонка",
  mouse: "Мышь",
  keyboard: "Клавиатура",
  gamepad: "Геймпад",
  pen: "Перо",
  phone: "Телефон",
  watch: "Часы",
  unknown: "Неизвестный тип",
};

export const STATUS_LABEL: Record<DeviceStatus, string> = {
  connected: "Подключено",
  paired: "Сопряжено",
  offline: "Отключено",
  nearby: "Поблизости",
};

export const TYPE_GROUP_LABEL: Record<TypeGroup, string> = {
  all: "Все типы",
  audio: "Аудио",
  input: "Устройства ввода",
  other: "Другое",
};

const KIND_GROUP: Record<DeviceKind, Exclude<TypeGroup, "all">> = {
  headphones: "audio",
  earbuds: "audio",
  speaker: "audio",
  mouse: "input",
  keyboard: "input",
  gamepad: "input",
  pen: "input",
  phone: "other",
  watch: "other",
  unknown: "other",
};

const STATUS_ORDER: Record<DeviceStatus, number> = { connected: 0, paired: 1, offline: 2, nearby: 3 };

export function matchesTab(status: DeviceStatus, tab: Tab): boolean {
  if (tab === "all") return true;
  if (tab === "paired") return status === "paired" || status === "offline";
  return status === tab;
}

export interface DeviceFilter {
  query: string;
  tab: Tab;
  group: TypeGroup;
}

/** Search matches name, type, vendor and address; result is ordered connected → paired → offline → nearby. */
export function filterDevices(devices: Device[], { query, tab, group }: DeviceFilter): Device[] {
  const q = query.trim().toLowerCase();
  return devices
    .filter((d) => matchesTab(d.status, tab))
    .filter((d) => group === "all" || KIND_GROUP[d.kind] === group)
    .filter(
      (d) =>
        q === "" ||
        [d.name, KIND_LABEL[d.kind], d.vendor, d.address].some((v) => v.toLowerCase().includes(q)),
    )
    .sort((a, b) => STATUS_ORDER[a.status] - STATUS_ORDER[b.status]);
}

/** A single number for list rows: earbuds show the weaker bud. */
export function batteryPercent(battery: Battery): number {
  return battery.kind === "single" ? battery.level : Math.min(battery.left, battery.right);
}

export type BatteryTone = "ok" | "low" | "critical";

export function batteryTone(level: number): BatteryTone {
  if (level <= 15) return "critical";
  if (level <= 30) return "low";
  return "ok";
}

export function signalQuality(rssi: number): { bars: 1 | 2 | 3 | 4; label: string } {
  if (rssi >= -55) return { bars: 4, label: "Отличный" };
  if (rssi >= -68) return { bars: 3, label: "Хороший" };
  if (rssi >= -80) return { bars: 2, label: "Средний" };
  return { bars: 1, label: "Слабый" };
}

export const INITIAL_DEVICES: Device[] = [
  {
    id: "wh1000xm5",
    name: "Sony WH-1000XM5",
    kind: "headphones",
    status: "connected",
    battery: { kind: "single", level: 78 },
    lastActive: "Активно сейчас",
    address: "AC:80:0A:3F:21:B4",
    vendor: "Sony",
    btVersion: "5.2",
    profiles: ["A2DP", "AVRCP", "HFP"],
    codec: "LDAC",
    rssi: -48,
    pairedAt: "14 марта 2026",
    autoConnect: true,
  },
  {
    id: "mxmaster",
    name: "MX Master 3S",
    kind: "mouse",
    status: "connected",
    battery: { kind: "single", level: 54 },
    lastActive: "Активно сейчас",
    address: "D4:1A:7C:90:5E:12",
    vendor: "Logitech",
    btVersion: "5.0 LE",
    profiles: ["HID over GATT"],
    codec: null,
    rssi: -52,
    pairedAt: "2 февраля 2026",
    autoConnect: true,
  },
  {
    id: "keychron",
    name: "Keychron K3 Pro",
    kind: "keyboard",
    status: "connected",
    battery: { kind: "single", level: 12 },
    lastActive: "Активно сейчас",
    address: "6C:93:08:A1:44:E7",
    vendor: "Keychron",
    btVersion: "5.1",
    profiles: ["HID"],
    codec: null,
    rssi: -57,
    pairedAt: "2 февраля 2026",
    autoConnect: true,
  },
  {
    id: "airpods",
    name: "AirPods Pro",
    kind: "earbuds",
    status: "paired",
    battery: { kind: "buds", left: 92, right: 88, case: 64 },
    lastActive: "Вчера, 21:40",
    address: "F0:B3:EC:17:6D:09",
    vendor: "Apple",
    btVersion: "5.3",
    profiles: ["A2DP", "AVRCP", "HFP"],
    codec: "AAC",
    rssi: -63,
    pairedAt: "28 августа 2026",
    autoConnect: false,
  },
  {
    id: "pixel",
    name: "Pixel 8",
    kind: "phone",
    status: "paired",
    battery: null,
    lastActive: "1 час назад",
    address: "3C:28:6D:5B:E0:71",
    vendor: "Google",
    btVersion: "5.3",
    profiles: ["PAN", "OPP", "PBAP"],
    codec: null,
    rssi: -66,
    pairedAt: "9 октября 2026",
    autoConnect: false,
  },
  {
    id: "xbox",
    name: "Xbox Wireless Controller",
    kind: "gamepad",
    status: "offline",
    battery: null,
    lastActive: "3 дня назад",
    address: "98:7A:14:C2:0B:5D",
    vendor: "Microsoft",
    btVersion: "5.0 LE",
    profiles: ["HID over GATT"],
    codec: null,
    rssi: null,
    pairedAt: "19 июня 2026",
    autoConnect: true,
  },
  {
    id: "jbl",
    name: "JBL Flip 6",
    kind: "speaker",
    status: "offline",
    battery: { kind: "single", level: 35 },
    lastActive: "12 ноября",
    address: "B8:F6:53:2E:9A:C0",
    vendor: "JBL",
    btVersion: "5.1",
    profiles: ["A2DP", "AVRCP"],
    codec: "SBC",
    rssi: null,
    pairedAt: "4 июля 2026",
    autoConnect: false,
  },
  {
    id: "watch",
    name: "Galaxy Watch6",
    kind: "watch",
    status: "nearby",
    battery: null,
    lastActive: "Обнаружено 2 мин назад",
    address: "24:5A:B5:0C:77:1E",
    vendor: "Samsung",
    btVersion: "5.3 LE",
    profiles: ["GATT"],
    codec: null,
    rssi: -71,
    pairedAt: null,
    autoConnect: false,
  },
  {
    id: "pen",
    name: "Surface Slim Pen 2",
    kind: "pen",
    status: "nearby",
    battery: null,
    lastActive: "Обнаружено 2 мин назад",
    address: "70:BC:10:E4:3A:86",
    vendor: "Microsoft",
    btVersion: "5.0 LE",
    profiles: ["HID over GATT"],
    codec: null,
    rssi: -62,
    pairedAt: null,
    autoConnect: false,
  },
];

/** Devices a scan adds to the "nearby" list. */
export const SCAN_RESULTS: Device[] = [
  {
    id: "bose",
    name: "Bose QC Ultra",
    kind: "headphones",
    status: "nearby",
    battery: null,
    lastActive: "Обнаружено только что",
    address: "4C:87:5D:A9:12:F3",
    vendor: "Bose",
    btVersion: "5.3",
    profiles: ["A2DP", "AVRCP", "HFP"],
    codec: null,
    rssi: -77,
    pairedAt: null,
    autoConnect: false,
  },
  {
    id: "unknown",
    name: "Неизвестное устройство",
    kind: "unknown",
    status: "nearby",
    battery: null,
    lastActive: "Обнаружено только что",
    address: "5E:02:C9:7B:D1:40",
    vendor: "Не определён",
    btVersion: "LE",
    profiles: ["GATT"],
    codec: null,
    rssi: -89,
    pairedAt: null,
    autoConnect: false,
  },
];
