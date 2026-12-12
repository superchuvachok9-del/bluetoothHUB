import { ArrowLeft, Link2, LoaderCircle, Plus, Trash2, Unlink } from "lucide-react";

import { Switch } from "@/components/ui/switch";
import { KIND_LABEL, signalQuality, type Device } from "@/lib/devices";
import { BatteryBar, DeviceTile, HubButton, SignalBars, StatusBadge } from "./parts";

interface DetailPanelProps {
  device: Device | null;
  busyLabel: string | null;
  onBack: () => void;
  onConnect: () => void;
  onDisconnect: () => void;
  onForget: () => void;
  onToggleAuto: (value: boolean) => void;
  nativeMode?: boolean;
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-baseline justify-between gap-4 py-2.5">
      <dt className="shrink-0 text-xs text-faint">{label}</dt>
      <dd className="min-w-0 truncate text-right text-[12.5px] text-foreground">{children}</dd>
    </div>
  );
}

function SectionLabel({ children }: { children: React.ReactNode }) {
  return (
    <h3 className="mb-3 text-[10.5px] font-medium tracking-[0.08em] text-faint uppercase">
      {children}
    </h3>
  );
}

export function DetailPanel({
  device,
  busyLabel,
  onBack,
  onConnect,
  onDisconnect,
  onForget,
  onToggleAuto,
  nativeMode = false,
}: DetailPanelProps) {
  if (!device) {
    return (
      <div className="flex h-full flex-col items-center justify-center px-8 text-center">
        <p className="text-[13px] font-medium text-foreground">Устройство не выбрано</p>
        <p className="mt-1 text-xs leading-5 text-faint">
          Выберите устройство в списке, чтобы увидеть заряд, сигнал и свойства.
        </p>
      </div>
    );
  }

  const isPaired = device.status !== "nearby";
  const busy = busyLabel !== null;

  return (
    <div className="flex h-full flex-col overflow-y-auto">
      <div className="px-6 pt-6 pb-6">
        <HubButton variant="ghost" size="sm" onClick={onBack} className="mb-3 -ml-2 @3xl:hidden">
          <ArrowLeft />К списку
        </HubButton>
        <div className="flex items-start gap-4">
          <DeviceTile kind={device.kind} status={device.status} size="lg" />
          <div className="min-w-0 flex-1 pt-0.5">
            <h2 className="truncate text-base leading-6 font-semibold tracking-[-0.01em]">
              {device.name}
            </h2>
            <p className="truncate text-xs text-muted-foreground">
              {KIND_LABEL[device.kind]}
            </p>
            <StatusBadge status={device.status} busyLabel={busyLabel} className="mt-1.5" />
          </div>
        </div>
        <div className="mt-5 flex gap-2">
          {device.status === "connected" && (
            <HubButton size="md" className="flex-1" disabled={busy} onClick={onDisconnect}>
              {busy ? <LoaderCircle className="animate-spin" /> : <Unlink />}
              Отключить
            </HubButton>
          )}
          {device.status === "paired" && (
            <HubButton
              variant="primary"
              size="md"
              className="flex-1"
              disabled={busy}
              onClick={onConnect}
            >
              {busy ? <LoaderCircle className="animate-spin" /> : <Link2 />}
              Подключить
            </HubButton>
          )}
          {device.status === "nearby" && (
            <HubButton
              variant="primary"
              size="md"
              className="flex-1"
              disabled={busy}
              onClick={onConnect}
            >
              {busy ? <LoaderCircle className="animate-spin" /> : <Plus />}
              Сопрячь и подключить
            </HubButton>
          )}
          {device.status === "offline" && (
            <HubButton variant="primary" size="md" className="flex-1" disabled={busy} onClick={onConnect}>
              {busy ? <LoaderCircle className="animate-spin" /> : <Link2 />}
              Подключить
            </HubButton>
          )}
          {isPaired && (
            <HubButton
              variant="danger"
              size="iconMd"
              disabled={busy}
              onClick={onForget}
              aria-label={`Забыть устройство ${device.name}`}
              title="Забыть устройство"
            >
              <Trash2 />
            </HubButton>
          )}
        </div>
        {device.status === "offline" && (
          <p className="mt-2 text-[11.5px] leading-4 text-faint">
            Включите устройство и поднесите его ближе — оно появится в списке как доступное.
          </p>
        )}
      </div>

      <div className="space-y-7 border-t border-border px-6 py-6">
        {device.battery && (
          <section>
            <SectionLabel>Заряд</SectionLabel>
            {device.battery.kind === "single" ? (
              <BatteryBar
                label={device.status === "offline" ? "При последнем подключении" : "Батарея"}
                level={device.battery.level}
              />
            ) : (
              <div className="flex gap-4">
                <BatteryBar label="Левый" level={device.battery.left} />
                <BatteryBar label="Правый" level={device.battery.right} />
                <BatteryBar label="Кейс" level={device.battery.case} />
              </div>
            )}
          </section>
        )}

        {isPaired && (
          <section className="flex items-center justify-between gap-4">
            <label htmlFor="auto-connect" className="min-w-0">
              <span className="block text-[12.5px] font-medium">Подключать автоматически</span>
              <span className="block text-[11.5px] leading-4 text-faint">
                {nativeMode ? "Автоподключение настраивается Windows и пока недоступно" : "Когда устройство рядом и включено"}
              </span>
            </label>
            <Switch
              id="auto-connect"
              checked={device.autoConnect}
              disabled={nativeMode}
              onCheckedChange={onToggleAuto}
            />
          </section>
        )}

        <section>
          <SectionLabel>Свойства</SectionLabel>
          <dl>
            {device.rssi !== null && (
              <Row label="Сигнал">
                <span className="inline-flex items-center gap-2">
                  <SignalBars rssi={device.rssi} />
                  {signalQuality(device.rssi).label}
                </span>
              </Row>
            )}
            <Row label="Адрес">
              <span className="font-mono text-[11.5px]">{device.address}</span>
            </Row>
            <Row label="Производитель">{device.vendor}</Row>
            {device.codec && <Row label="Кодек">{device.codec}</Row>}
            <Row label="Активность">{device.lastActive}</Row>
          </dl>
        </section>
      </div>
    </div>
  );
}
