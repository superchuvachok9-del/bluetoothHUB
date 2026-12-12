import { useEffect, useMemo, useRef, useState, type KeyboardEvent } from "react";
import { BluetoothOff, ListFilter, Minus, Radar, Search, Square, X } from "lucide-react";

import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Switch } from "@/components/ui/switch";
import {
  INITIAL_DEVICES,
  SCAN_RESULTS,
  TYPE_GROUP_LABEL,
  filterDevices,
  matchesTab,
  type Device,
  type Tab,
  type TypeGroup,
} from "@/lib/devices";
import { cn } from "@/lib/utils";
import { DetailPanel } from "./DetailPanel";
import { DeviceRow } from "./DeviceRow";
import { HubButton, HubMark } from "./parts";

const TABS: { id: Tab; label: string }[] = [
  { id: "all", label: "Все" },
  { id: "connected", label: "Подключённые" },
  { id: "paired", label: "Сопряжённые" },
  { id: "nearby", label: "Поблизости" },
];

const SECTIONS: { id: Exclude<Tab, "all">; label: string }[] = [
  { id: "connected", label: "Подключены" },
  { id: "paired", label: "Сопряжены" },
  { id: "nearby", label: "Поблизости" },
];

const TYPE_GROUPS: TypeGroup[] = ["all", "audio", "input", "other"];

export function HubWindow({ width, height, nativeMode = false }: { width: number; height: number; nativeMode?: boolean }) {
  const [devices, setDevices] = useState<Device[]>(nativeMode ? [] : INITIAL_DEVICES);
  const [busy, setBusy] = useState<Record<string, string>>({});
  const [selectedId, setSelectedId] = useState<string | null>(nativeMode ? null : "wh1000xm5");
  const [detailOpen, setDetailOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [tab, setTab] = useState<Tab>("all");
  const [group, setGroup] = useState<TypeGroup>("all");
  const [scanning, setScanning] = useState(false);
  const [adapterOn, setAdapterOn] = useState(true);
  const [lastScan, setLastScan] = useState("2 мин назад");
  const [notice, setNotice] = useState<string | null>(null);
  const [newIds, setNewIds] = useState<string[]>([]);

  const searchRef = useRef<HTMLInputElement>(null);
  const listRef = useRef<HTMLDivElement>(null);
  const timers = useRef<number[]>([]);

  useEffect(() => {
    const onKey = (e: globalThis.KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        searchRef.current?.focus();
      }
    };
    window.addEventListener("keydown", onKey);
    const pending = timers.current;
    return () => {
      window.removeEventListener("keydown", onKey);
      pending.forEach((t) => window.clearTimeout(t));
    };
  }, []);

  useEffect(() => {
    if (!nativeMode) return;
    const bridge = (window as Window & { chrome?: { webview?: { postMessage: (value: unknown) => void; addEventListener: (name: string, handler: (event: MessageEvent) => void) => void; removeEventListener: (name: string, handler: (event: MessageEvent) => void) => void } } }).chrome?.webview;
    if (!bridge) return;
    const receive = (event: MessageEvent) => {
      const message = event.data as { type?: string; devices?: Device[]; adapterOn?: boolean; lastScan?: string; deviceId?: string; success?: boolean; message?: string };
      if (message.type === "devices" && message.devices) {
        setDevices(message.devices);
        setSelectedId((current) => current && message.devices!.some((device) => device.id === current) ? current : message.devices![0]?.id ?? null);
        setNewIds(message.devices.map((device) => device.id));
        setScanning(false);
        setLastScan("только что");
      }
      if (message.type === "scanStarted") setScanning(true);
      if (message.type === "scanFailed") setScanning(false);
      if (message.type === "adapter" && typeof message.adapterOn === "boolean") setAdapterOn(message.adapterOn);
      if (message.type === "operationResult") {
        if (message.deviceId) setBusy((current) => { const next = { ...current }; delete next[message.deviceId!]; return next; });
        setNotice(message.message ?? (message.success ? "Готово." : "Операция не выполнена."));
        window.setTimeout(() => setNotice(null), 5000);
      }
    };
    bridge.addEventListener("message", receive);
    bridge.postMessage({ type: "ready" });
    return () => bridge.removeEventListener("message", receive);
  }, [nativeMode]);

  // Resizing the window returns a narrow layout to the list instead of a stale overlay.
  useEffect(() => setDetailOpen(false), [width]);

  const later = (fn: () => void, ms: number) => {
    timers.current.push(window.setTimeout(fn, ms));
  };

  const patch = (id: string, change: Partial<Device>) =>
    setDevices((list) => list.map((d) => (d.id === id ? { ...d, ...change } : d)));

  const runBusy = (id: string, label: string, ms: number, done: () => void) => {
    setBusy((b) => ({ ...b, [id]: label }));
    later(() => {
      setBusy((b) => {
        const next = { ...b };
        delete next[id];
        return next;
      });
      done();
    }, ms);
  };

  const connect = (d: Device) => {
    if (busy[d.id]) return;
    if (nativeMode) { setBusy((b) => ({ ...b, [d.id]: d.status === "nearby" ? "Сопряжение…" : "Подключение…" })); (window as any).chrome?.webview?.postMessage({ type: d.status === "nearby" ? "pair" : "connect", deviceId: d.id, nativeId: d.nativeId ?? "" }); return; }
    if (d.status === "nearby") {
      runBusy(d.id, "Сопряжение…", 1800, () =>
        patch(d.id, {
          status: "connected",
          lastActive: "Активно сейчас",
          pairedAt: "Сегодня",
          autoConnect: true,
        }),
      );
    } else {
      runBusy(d.id, "Подключение…", 1400, () =>
        patch(d.id, { status: "connected", lastActive: "Активно сейчас" }),
      );
    }
  };

  const disconnect = (d: Device) => {
    if (busy[d.id]) return;
    if (nativeMode) { setBusy((b) => ({ ...b, [d.id]: "Отключение…" })); (window as any).chrome?.webview?.postMessage({ type: "disconnect", deviceId: d.id, nativeId: d.nativeId ?? "" }); return; }
    runBusy(d.id, "Отключение…", 700, () =>
      patch(d.id, { status: "paired", lastActive: "Только что" }),
    );
  };

  const forget = (d: Device) => {
    if (nativeMode) { setBusy((b) => ({ ...b, [d.id]: "Удаление…" })); (window as any).chrome?.webview?.postMessage({ type: "forget", deviceId: d.id, nativeId: d.nativeId ?? "" }); return; }
    if (d.rssi !== null) {
      patch(d.id, {
        status: "nearby",
        pairedAt: null,
        autoConnect: false,
        lastActive: "Обнаружено только что",
      });
    } else {
      setDevices((list) => list.filter((x) => x.id !== d.id));
      setSelectedId(null);
      setDetailOpen(false);
    }
  };

  const scan = () => {
    if (scanning || !adapterOn) return;
    if (nativeMode) {
      setScanning(true);
      (window as any).chrome?.webview?.postMessage({ type: "scan" });
      return;
    }
    setScanning(true);
    later(() => {
      setDevices((list) => {
        const known = new Set(list.map((d) => d.id));
        return [...list, ...SCAN_RESULTS.filter((d) => !known.has(d.id))];
      });
      setNewIds(SCAN_RESULTS.map((d) => d.id));
      setScanning(false);
      setLastScan("только что");
    }, 2600);
  };

  const searched = useMemo(
    () => filterDevices(devices, { query, tab: "all", group }),
    [devices, query, group],
  );
  const visible = useMemo(() => searched.filter((d) => matchesTab(d.status, tab)), [searched, tab]);
  const count = (t: Tab) => searched.filter((d) => matchesTab(d.status, t)).length;
  const selected = devices.find((d) => d.id === selectedId) ?? null;
  const filtersActive = query.trim() !== "" || group !== "all";

  const onListKey = (e: KeyboardEvent<HTMLDivElement>) => {
    if (e.key !== "ArrowDown" && e.key !== "ArrowUp") return;
    e.preventDefault();
    const ids = visible.map((d) => d.id);
    const current = selectedId ? ids.indexOf(selectedId) : -1;
    const step = e.key === "ArrowDown" ? 1 : -1;
    const next = ids[Math.min(ids.length - 1, Math.max(0, current + step))];
    if (!next) return;
    setSelectedId(next);
    listRef.current?.querySelector<HTMLElement>(`[data-row="${next}"]`)?.focus();
  };

  return (
    <div
      className="@container relative flex max-w-full flex-col overflow-hidden rounded-xl border border-border-strong bg-window text-foreground shadow-window transition-[width,height] duration-300 ease-out motion-reduce:transition-none"
      style={{ width, height }}
      role="application"
      aria-label="Bluetooth Hub"
    >
      {/* Title bar: brand, global search, adapter switch, window controls */}
      <header className="flex h-10 shrink-0 items-center gap-3 border-b border-border pl-3">
        <div className="flex shrink-0 items-center gap-2 @3xl:w-[150px]">
          <HubMark className="size-[18px]" />
          <span className="hidden text-[12.5px] font-medium tracking-[-0.005em] @xl:inline">
            Bluetooth Hub
          </span>
        </div>

        <label className="group mx-auto flex h-7 w-full max-w-[320px] min-w-0 items-center gap-2 rounded-md border border-border bg-background/60 px-2.5 transition-colors duration-150 focus-within:border-primary/60 focus-within:bg-background hover:border-border-strong">
          <Search className="size-3.5 shrink-0 text-faint" aria-hidden="true" />
          <input
            ref={searchRef}
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Escape") {
                setQuery("");
                e.currentTarget.blur();
              }
            }}
            placeholder="Поиск по имени, типу или адресу"
            aria-label="Поиск устройств"
            className="h-full min-w-0 flex-1 bg-transparent text-[12.5px] outline-hidden placeholder:text-faint"
          />
          {query ? (
            <button
              type="button"
              onClick={() => setQuery("")}
              aria-label="Очистить поиск"
              className="rounded p-0.5 text-faint outline-hidden transition-colors hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring"
            >
              <X className="size-3" />
            </button>
          ) : (
            <kbd className="hidden shrink-0 rounded border border-border px-1 font-mono text-[10px] leading-4 text-faint @xl:block">
              Ctrl K
            </kbd>
          )}
        </label>

        <div className="flex shrink-0 items-center gap-2">
          <label
            htmlFor="adapter"
            className="hidden text-xs text-muted-foreground select-none @xl:block"
          >
            Bluetooth
          </label>
          <Switch
            id="adapter"
            checked={adapterOn}
            onCheckedChange={(value) => nativeMode ? (window as any).chrome?.webview?.postMessage({ type: "setBluetooth", enabled: value }) : setAdapterOn(value)}
            aria-label="Bluetooth"
          />
        </div>

        {/* Window controls belong to the OS window frame; shown here for context only. */}
        <div aria-hidden="true" className="flex h-full shrink-0 text-muted-foreground">
          <span className="flex w-10 items-center justify-center">
            <Minus className="size-3.5" strokeWidth={1.5} />
          </span>
          <span className="flex w-10 items-center justify-center">
            <Square className="size-[11px]" strokeWidth={1.5} />
          </span>
          <span className="flex w-10 items-center justify-center">
            <X className="size-3.5" strokeWidth={1.5} />
          </span>
        </div>
      </header>

      {/* Toolbar: status tabs double as navigation, then type filter and scan */}
      <div className="relative flex h-12 shrink-0 items-center gap-2 border-b border-border px-3">
        <div
          role="tablist"
          aria-label="Состояние устройств"
          className="flex min-w-0 flex-1 items-center gap-0.5 overflow-x-auto"
        >
          {TABS.map((t) => {
            const active = tab === t.id;
            return (
              <button
                key={t.id}
                type="button"
                role="tab"
                aria-selected={active}
                onClick={() => setTab(t.id)}
                className={cn(
                  "flex h-7 shrink-0 items-center gap-1.5 rounded-md px-3 text-[12.5px] outline-hidden transition-colors duration-150 focus-visible:ring-2 focus-visible:ring-ring active:scale-[0.98]",
                  active
                    ? "bg-elevated font-medium text-foreground"
                    : "text-muted-foreground hover:bg-hover hover:text-foreground",
                )}
              >
                {t.label}
                <span
                  className={cn(
                    "font-mono text-[10.5px] tabular-nums",
                    active ? "text-muted-foreground" : "text-faint",
                  )}
                >
                  {adapterOn ? count(t.id) : 0}
                </span>
              </button>
            );
          })}
        </div>

        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <HubButton
              variant="ghost"
              size="sm"
              aria-label={`Тип устройств: ${TYPE_GROUP_LABEL[group]}`}
              className={cn(group !== "all" && "bg-primary/12 text-primary hover:text-primary")}
            >
              <ListFilter />
              <span className="hidden @3xl:inline">{TYPE_GROUP_LABEL[group]}</span>
            </HubButton>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="min-w-[180px]">
            <DropdownMenuRadioGroup value={group} onValueChange={(v) => setGroup(v as TypeGroup)}>
              {TYPE_GROUPS.map((g) => (
                <DropdownMenuRadioItem key={g} value={g} className="text-[12.5px]">
                  {TYPE_GROUP_LABEL[g]}
                </DropdownMenuRadioItem>
              ))}
            </DropdownMenuRadioGroup>
          </DropdownMenuContent>
        </DropdownMenu>

        <HubButton
          variant="primary"
          size="sm"
          onClick={scan}
          disabled={!adapterOn}
          aria-busy={scanning}
          aria-label={scanning ? "Идёт сканирование" : "Сканировать"}
          className={cn(scanning && "pointer-events-none")}
        >
          <Radar className={cn(scanning && "animate-spin motion-reduce:animate-none")} />
          <span className="hidden @xl:inline">{scanning ? "Сканирование…" : "Сканировать"}</span>
        </HubButton>

        {scanning && (
          <span
            aria-hidden="true"
            className="absolute inset-x-0 -bottom-px h-px overflow-hidden bg-primary/15"
          >
            <span className="block h-full w-1/3 animate-scan-line bg-primary motion-reduce:w-full motion-reduce:animate-none" />
          </span>
        )}
      </div>

      {/* Body: device list + detail panel (overlay in narrow windows) */}
      <div className="relative flex min-h-0 flex-1 overflow-hidden">
        <div
          ref={listRef}
          onKeyDown={onListKey}
          className="min-w-0 flex-1 overflow-y-auto px-3 pt-1 pb-5"
        >
          {!adapterOn ? (
            <EmptyState
              icon={<BluetoothOff className="size-5" strokeWidth={1.5} />}
              title="Bluetooth выключен"
              text="Включите адаптер, чтобы видеть и подключать устройства."
              action={
                <HubButton variant="primary" size="md" onClick={() => setAdapterOn(true)}>
                  Включить Bluetooth
                </HubButton>
              }
            />
          ) : visible.length === 0 && !scanning ? (
            filtersActive ? (
              <EmptyState
                icon={<Search className="size-5" strokeWidth={1.5} />}
                title="Ничего не найдено"
                text="Попробуйте изменить запрос или сбросить фильтр по типу."
                action={
                  <HubButton
                    size="md"
                    onClick={() => {
                      setQuery("");
                      setGroup("all");
                    }}
                  >
                    Сбросить фильтры
                  </HubButton>
                }
              />
            ) : (
              <EmptyState
                icon={<Radar className="size-5" strokeWidth={1.5} />}
                title="Здесь пока пусто"
                text="Запустите сканирование, чтобы найти устройства поблизости."
                action={
                  <HubButton variant="primary" size="md" onClick={scan}>
                    Сканировать
                  </HubButton>
                }
              />
            )
          ) : (
            SECTIONS.map((section) => {
              const items = visible.filter((d) => matchesTab(d.status, section.id));
              const showScanRow = scanning && section.id === "nearby" && matchesTab("nearby", tab);
              if (items.length === 0 && !showScanRow) return null;
              return (
                <section key={section.id} aria-label={section.label}>
                  <h3 className="px-3 pt-6 pb-2 text-[10.5px] font-medium tracking-[0.08em] text-faint uppercase">
                    {section.label}
                  </h3>
                  {items.map((d) => (
                    <DeviceRow
                      key={d.id}
                      device={d}
                      selected={d.id === selectedId}
                      busyLabel={busy[d.id] ?? null}
                      isNew={newIds.includes(d.id)}
                      onSelect={() => {
                        setSelectedId(d.id);
                        setDetailOpen(true);
                      }}
                      onPrimaryAction={() => (d.status === "connected" ? disconnect(d) : connect(d))}
                    />
                  ))}
                  {showScanRow && (
                    <div
                      className="flex h-[60px] items-center gap-3.5 px-3"
                      role="status"
                      aria-label="Идёт поиск устройств"
                    >
                      <span className="size-9 animate-pulse rounded-[10px] bg-elevated motion-reduce:animate-none" />
                      <span className="space-y-1.5">
                        <span className="block h-2.5 w-36 animate-pulse rounded bg-elevated motion-reduce:animate-none" />
                        <span className="block h-2 w-24 animate-pulse rounded bg-elevated motion-reduce:animate-none" />
                      </span>
                    </div>
                  )}
                </section>
              );
            })
          )}
        </div>

        <aside
          data-open={detailOpen && adapterOn}
          aria-label="Сведения об устройстве"
          className="invisible absolute inset-0 z-20 translate-x-full bg-panel transition-[translate,visibility] duration-200 ease-out data-[open=true]:visible data-[open=true]:translate-x-0 motion-reduce:transition-none @3xl:visible! @3xl:static @3xl:w-[312px] @3xl:shrink-0 @3xl:translate-x-0! @3xl:border-l @3xl:border-border"
        >
          <DetailPanel
            device={adapterOn ? selected : null}
            busyLabel={selected ? (busy[selected.id] ?? null) : null}
            onBack={() => setDetailOpen(false)}
            onConnect={() => selected && connect(selected)}
            onDisconnect={() => selected && disconnect(selected)}
            onForget={() => selected && forget(selected)}
            onToggleAuto={(value) => selected && !nativeMode && patch(selected.id, { autoConnect: value })}
            nativeMode={nativeMode}
          />
        </aside>
      </div>

      {/* Status bar */}
      <footer className="flex h-8 shrink-0 items-center justify-between gap-4 border-t border-border px-3 text-[11.5px] text-faint">
        <span className="flex min-w-0 items-center gap-1.5">
          <span
            aria-hidden="true"
            className={cn("size-1.5 shrink-0 rounded-full", adapterOn ? "bg-success" : "bg-faint")}
          />
          <span className="truncate">
            {adapterOn ? "Intel Wireless Bluetooth 5.3" : "Адаптер выключен"}
          </span>
        </span>
        <span className="shrink-0" role="status">
          {!adapterOn
            ? "Сканирование недоступно"
            : scanning
              ? "Поиск устройств…"
              : notice ?? `Сканирование: ${lastScan}`}
        </span>
      </footer>
    </div>
  );
}

function EmptyState({
  icon,
  title,
  text,
  action,
}: {
  icon: React.ReactNode;
  title: string;
  text: string;
  action: React.ReactNode;
}) {
  return (
    <div className="flex h-full flex-col items-center justify-center px-8 text-center">
      <span className="flex size-11 items-center justify-center rounded-xl border border-border-strong bg-elevated text-muted-foreground">
        {icon}
      </span>
      <p className="mt-3 text-[13.5px] font-medium">{title}</p>
      <p className="mt-1 max-w-[260px] text-xs leading-5 text-faint">{text}</p>
      <div className="mt-4">{action}</div>
    </div>
  );
}
