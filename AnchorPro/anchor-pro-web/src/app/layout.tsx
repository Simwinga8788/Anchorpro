import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "Anchor Pro — Production Planning & Service Operation Tool",
  description: "Production & Service Operations Management System",
  manifest: "/manifest.json",
  appleWebApp: {
    capable: true,
    statusBarStyle: "black-translucent",
    title: "AnchorPro",
  },
  other: {
    "mobile-web-app-capable": "yes",
    "msapplication-TileColor": "#2383E2",
    "msapplication-tap-highlight": "no",
  },
};

import { AuthProvider } from "@/lib/AuthContext";
import { DictionaryProvider } from "@/lib/DictionaryContext";
import { ThemeProvider } from "@/lib/ThemeContext";
import { NotificationsProvider } from "@/lib/NotificationsContext";
import { ToastProvider } from "@/components/ui/ToastProvider";

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="en">
      <head>
        <link rel="preconnect" href="https://fonts.googleapis.com" />
        <link rel="preconnect" href="https://fonts.gstatic.com" crossOrigin="anonymous" />
        <link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=Barlow:wght@400;500;600;700&family=Barlow+Condensed:wght@500;600;700&family=Barlow+Semi+Condensed:wght@500;600;700&display=swap" rel="stylesheet" />

        {/* PWA */}
        <link rel="manifest" href="/manifest.json" />
        <meta name="theme-color" content="#1D4ED8" />
        <link rel="apple-touch-icon" href="/AnchorPro_pwa_icon_192.png" />
        <meta name="apple-mobile-web-app-capable" content="yes" />
        <meta name="apple-mobile-web-app-status-bar-style" content="default" />
        <meta name="apple-mobile-web-app-title" content="AnchorPro" />
        <meta name="mobile-web-app-capable" content="yes" />
      </head>
      <body>
        <ThemeProvider>
          <ToastProvider>
            <AuthProvider>
              <DictionaryProvider>
                <NotificationsProvider>
                  {children}
                </NotificationsProvider>
              </DictionaryProvider>
            </AuthProvider>
          </ToastProvider>
        </ThemeProvider>
      </body>
    </html>
  );
}
