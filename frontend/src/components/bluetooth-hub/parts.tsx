import {
  CircleHelp,
  Gamepad2,
  Headphones,
  Keyboard,
  LoaderCircle,
  Mouse,
  Pen,
  Smartphone,
  Speaker,
  Watch,
  type LucideIcon,
} from "lucide-react";
import { cva, type VariantProps } from "class-variance-authority";
import type { ButtonHTMLAttributes, SVGProps } from "react";

import {
  STATUS_LABEL,
  batteryTone,
  signalQuality,
  type DeviceKind,
  type DeviceStatus,
} from "@/lib/devices";
import { cn } from "@/lib/utils";

export function HubMark({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 64 64" className={className} aria-hidden="true">
      <rect width="64" height="64" rx="16" fill="var(--primary)" />
      <path
        d="m22 22 20 20-10 10V12l10 10-20 20"
        fill="none"
        stroke="var(--primary-foreground)"
        strokeWidth="5"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}

function EarbudsIcon(props: SVGProps<SVGSVGElement>) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      {...props}
    >
      <path d="M8.5 11V19" />
      <path d="M8.5 11a3.5 3.5 0 1 1 0-7 3.5 3.5 0 0 1 0 7Z" />
      <path d="M15.5 11V19" />
      <path d="M15.5 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Z" />
    </svg>
  );
}

const KIND_ICON: Record<Exclude<DeviceKind, "earbuds">, LucideIcon> = {
  headphones: Headphones,
  speaker: Speaker,
  mouse: Mouse,
  keyboard: Keyboard,
  gamepad: Gamepad2,
  pen: Pen,
  phone: Smartphone,
  watch: Watch,
  unknown: CircleHelp,
};

const TILE_BY_STATUS: Record<DeviceStatus, string> = {
  connected: "border-primary/30 bg-primary/12 text-primary",
  paired: "border-border-strong bg-elevated text-foreground",
  offline: "border-border bg-transparent text-faint",
  nearby: "border-dashed border-border-strong bg-transparent text-muted-foreground",
};

export function DeviceTile({
  kind,
  status,
  size = "md",
}: {
  kind: DeviceKind;
  status: DeviceStatus;
  size?: "md" | "lg";
}) {
  const iconClass = size === "lg" ? "size-[22px]" : "size-[17px]";
  const Icon = kind === "earbuds" ? null : KIND_ICON[kind];
  return (
    <span
      aria-hidden="true"
      className={cn(
        "flex shrink-0 items-center justify-center border transition-colors duration-200",
        size === "lg" ? "size-12 rounded-xl" : "size-9 rounded-[10px]",
        TILE_BY_STATUS[status],
      )}
    >
      {Icon ? (
        <Icon className={iconClass} strokeWidth={1.75} />
      ) : (
        <EarbudsIcon className={iconClass} strokeWidth={1.75} />
      )}
    </span>
  );
}

export function StatusBadge({
  status,
  busyLabel,
  className,
}: {
  status: DeviceStatus;
  busyLabel?: string | null;
  className?: string;
}) {
  if (busyLabel) {
    return (
      <span className={cn("flex items-center gap-1.5 text-xs text-primary", className)}>
        <LoaderCircle className="size-3 animate-spin motion-reduce:animate-none" />
        {busyLabel}
      </span>
    );
  }
  return (
    <span
      className={cn(
        "flex items-center gap-1.5 text-xs",
        status === "connected" && "text-success",
        status === "paired" && "text-muted-foreground",
        status === "offline" && "text-faint",
        status === "nearby" && "text-muted-foreground",
        className,
      )}
    >
      <span
        aria-hidden="true"
        className={cn(
          "size-1.5 shrink-0 rounded-full",
          status === "connected" && "animate-pulse-dot bg-success motion-reduce:animate-none",
          status === "paired" && "bg-muted-foreground",
          status === "offline" && "border border-faint",
          status === "nearby" && "border border-dashed border-muted-foreground",
        )}
      />
      {STATUS_LABEL[status]}
    </span>
  );
}

const TONE_FILL = { ok: "bg-foreground/75", low: "bg-warning", critical: "bg-destructive" } as const;
const TONE_TEXT = {
  ok: "text-muted-foreground",
  low: "text-warning",
  critical: "text-destructive",
} as const;

/** Battery glyph with a proportional fill and a numeric value. */
export function BatteryMeter({ level, className }: { level: number; className?: string }) {
  const tone = batteryTone(level);
  return (
    <span
      className={cn("flex items-center gap-1.5", className)}
      role="img"
      aria-label={`Заряд ${level}%`}
    >
      <span className="flex items-center">
        <span className="flex h-[10px] w-[19px] items-stretch rounded-[3px] border border-faint p-px">
          <span
            className={cn("rounded-[1.5px] transition-[width] duration-300", TONE_FILL[tone])}
            style={{ width: `${Math.max(level, 8)}%` }}
          />
        </span>
        <span className="h-1 w-px rounded-r-sm bg-faint" />
      </span>
      <span className={cn("font-mono text-[11.5px] tabular-nums", TONE_TEXT[tone])}>{level}%</span>
    </span>
  );
}

export function BatteryBar({ label, level }: { label: string; level: number }) {
  const tone = batteryTone(level);
  return (
    <div className="min-w-0 flex-1">
      <div className="flex items-baseline justify-between gap-2">
        <span className="truncate text-[11.5px] text-muted-foreground">{label}</span>
        <span className={cn("font-mono text-xs tabular-nums", TONE_TEXT[tone])}>{level}%</span>
      </div>
      <div className="mt-1.5 h-1 overflow-hidden rounded-full bg-elevated">
        <div
          className={cn("h-full rounded-full transition-[width] duration-300", TONE_FILL[tone])}
          style={{ width: `${level}%` }}
        />
      </div>
    </div>
  );
}

export function SignalBars({ rssi, className }: { rssi: number; className?: string }) {
  const { bars, label } = signalQuality(rssi);
  return (
    <span
      className={cn("flex items-end gap-[2px]", className)}
      role="img"
      aria-label={`Сигнал: ${label}`}
    >
      {[1, 2, 3, 4].map((n) => (
        <span
          key={n}
          className={cn("w-[3px] rounded-[1px]", n <= bars ? "bg-muted-foreground" : "bg-border-strong")}
          style={{ height: 3 + n * 2.5 }}
        />
      ))}
    </span>
  );
}

const hubButton = cva(
  "inline-flex shrink-0 items-center justify-center gap-1.5 rounded-md text-[12.5px] font-medium whitespace-nowrap outline-hidden transition-[background-color,border-color,color,transform] duration-150 focus-visible:ring-2 focus-visible:ring-ring active:scale-[0.97] disabled:pointer-events-none disabled:opacity-45 [&_svg]:size-3.5 [&_svg]:shrink-0",
  {
    variants: {
      variant: {
        primary: "bg-primary text-primary-foreground hover:bg-primary/88",
        secondary:
          "border border-border-strong bg-elevated text-foreground hover:border-faint hover:bg-accent",
        ghost: "text-muted-foreground hover:bg-hover hover:text-foreground",
        danger:
          "border border-border-strong text-muted-foreground hover:border-destructive/50 hover:bg-destructive/10 hover:text-destructive",
      },
      size: {
        sm: "h-7 px-2.5",
        md: "h-8 px-3",
        icon: "size-7",
        iconMd: "size-8",
      },
    },
    defaultVariants: { variant: "secondary", size: "sm" },
  },
);

export function HubButton({
  className,
  variant,
  size,
  type = "button",
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & VariantProps<typeof hubButton>) {
  return <button type={type} className={cn(hubButton({ variant, size }), className)} {...props} />;
}
