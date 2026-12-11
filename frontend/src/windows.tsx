import { useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import { HubWindow } from "./components/bluetooth-hub/HubWindow";
import "./styles.css";

function DesktopApp() {
  const [size, setSize] = useState({ width: window.innerWidth, height: window.innerHeight });
  useEffect(() => {
    const resize = () => setSize({ width: window.innerWidth, height: window.innerHeight });
    window.addEventListener("resize", resize);
    return () => window.removeEventListener("resize", resize);
  }, []);

  return (
    <main className="h-screen w-screen overflow-hidden bg-window">
      <HubWindow width={size.width} height={size.height} nativeMode />
    </main>
  );
}

createRoot(document.getElementById("root")!).render(<DesktopApp />);
