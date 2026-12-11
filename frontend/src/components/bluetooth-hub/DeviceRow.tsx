import { Link2, LoaderCircle, Plus, Unlink } from "lucide-react";

import { KIND_LABEL, STATUS_LABEL, batteryPercent, type Device } from "@/lib/devices";
import { cn } from "@/lib/utils";
import { BatteryMeter, DeviceTile, HubButton, SignalBars } from "./parts";

interface DeviceRowProps {
  device: Device;
  selected: boolean;
  busyLabel: string | null;
  isNew: boolean;
  onSelect: () => void;
  onPrimaryAction: () => void;
}

const ACTION = {
  connected: { label: "Отключить", Icon: Unlink },
  paired: { label: "Подключить", Icon: Link2 },
  nearby: { label: "Сопрячь", Icon: Plus },
} as const;

export function DeviceRow({
  device,
  selected,
  busyLabel,
  isNew,
  onSelect,
  onPrimaryAction,
}: DeviceRowProps) {
  const action = device.status === "offline" ? null : ACTION[device.status];
  return (
    <div
      className={cn(
        "relative flex h-[60px] items-center gap-3.5 rounded-[10px] px-3 transition-colors duration-150",
        selected ? "bg-elevated" : "hover:bg-hover",
        isNew && "animate-row-in motion-reduce:animate-none",
      )}
    >
      <button
        type="button"
        data-row={device.id}
        onClick={onSelect}
        aria-current={selected ? "true" : undefined}
        aria-label={`${device.name}, ${KIND_LABEL[device.kind]}, ${STATUS_LABEL[device.status]}`}
        className="absolute inset-0 rounded-[10px] outline-hidden focus-visible:ring-2 focus-visible:ring-ring"
      />
      {selected && (
        <span
          aria-hidden="true"
          className="absolute top-1/2 left-0 h-6 w-[3px] -translate-y-1/2 rounded-full bg-primary"
        />
      )}
      <DeviceTile kind={device.kind} status={device.status} />
      <div className="min-w-0 flex-1">
        <p
          className={cn(
            "truncate text-[13.5px] leading-5 font-medium",
            device.status === "offline" ? "text-muted-foreground" : "text-foreground",
          )}
        >
          {device.name}
        </p>
        <p className="mt-0.5 truncate text-xs leading-4 text-faint">
          {busyLabel ??
            (device.status === "connected"
              ? KIND_LABEL[device.kind]
              : `${KIND_LABEL[device.kind]} · ${device.lastActive}`)}
        </p>
      </div>
      <div className="flex w-[58px] shrink-0 justify-end">
        {device.status === "nearby" && device.rssi !== null ? (
          <SignalBars rssi={device.rssi} />
        ) : device.battery ? (
          <BatteryMeter
            level={batteryPercent(device.battery)}
            className={device.status === "offline" ? "opacity-55" : ""}
          />
        ) : (
          <span className="text-xs text-faint" title="Устройство не сообщает заряд">
            —
          </span>
        )}
      </div>
      <div className="relative z-10 flex size-7 shrink-0 items-center justify-center">
        {busyLabel ? (
          <LoaderCircle
            className="size-3.5 animate-spin text-primary motion-reduce:animate-none"
            aria-label={busyLabel}
          />
        ) : (
          action && (
            <HubButton
              variant="ghost"
              size="icon"
              onClick={onPrimaryAction}
              aria-label={`${action.label}: ${device.name}`}
              title={action.label}
            >
              <action.Icon />
            </HubButton>
          )
        )}
      </div>
    </div>
  );
}
