import React, { useState } from 'react';
import { Bell, Database, Plus, Radio } from 'lucide-react';
import { useSignalR } from '../../context/SignalRContext';
import type { Project } from '../../types';

interface TopBarProps {
  project: Project | null;
  cacheStatus: string;
  onOpenNewIssue: () => void;
}

export const TopBar: React.FC<TopBarProps> = ({ project, cacheStatus, onOpenNewIssue }) => {
  const { connectionState, notifications, unreadCount, markAllRead } = useSignalR();
  const [notifOpen, setNotifOpen] = useState(false);

  const signalrBadge =
    connectionState === 'Connected'
      ? { dot: 'bg-emerald-400 animate-pulse', text: 'text-emerald-300', label: 'SignalR Live' }
      : connectionState === 'Reconnecting' || connectionState === 'Connecting'
      ? { dot: 'bg-amber-400 animate-pulse', text: 'text-amber-300', label: connectionState }
      : { dot: 'bg-slate-500', text: 'text-slate-400', label: 'Offline' };

  return (
    <header className="h-14 border-b border-border bg-surface/80 backdrop-blur px-6 flex items-center justify-between gap-4 sticky top-0 z-20">
      <div className="flex items-center gap-3 min-w-0">
        {project ? (
          <>
            <span className="font-mono text-xs px-2 py-0.5 rounded bg-indigo-500/15 text-indigo-300 border border-indigo-500/30">
              {project.key}
            </span>
            <h1 className="text-sm font-semibold text-white truncate">{project.name}</h1>
            {project.gitHubRepository && (
              <span className="hidden md:inline-flex items-center text-[11px] font-mono text-slate-400 bg-canvas px-2 py-0.5 rounded border border-border">
                {project.gitHubRepository}
              </span>
            )}
          </>
        ) : (
          <h1 className="text-sm font-semibold text-slate-200">Workspace Overview</h1>
        )}
      </div>

      <div className="flex items-center gap-3">
        {/* Redis Cache Telemetry Pill */}
        {project && (
          <div
            title="Response header X-Cache from Redis/Versioned Query Cache"
            className="hidden sm:flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-canvas border border-border text-[11px]"
          >
            <Database className="w-3 h-3 text-sky-400" />
            <span className="text-slate-400">Redis:</span>
            <span className={cacheStatus === 'HIT' ? 'text-emerald-300 font-semibold' : 'text-amber-300 font-semibold'}>
              {cacheStatus}
            </span>
          </div>
        )}

        {/* SignalR Live Status */}
        <div className="flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-canvas border border-border text-[11px]">
          <Radio className="w-3 h-3 text-slate-400" />
          <span className={`w-2 h-2 rounded-full ${signalrBadge.dot}`} />
          <span className={signalrBadge.text}>{signalrBadge.label}</span>
        </div>

        {/* Notifications Bell */}
        <div className="relative">
          <button
            type="button"
            onClick={() => {
              setNotifOpen((o) => !o);
              markAllRead();
            }}
            className="relative p-2 rounded-lg bg-canvas border border-border text-slate-300 hover:text-white transition"
            title="Live Notifications"
          >
            <Bell className="w-4 h-4" />
            {unreadCount > 0 && (
              <span className="absolute -top-1 -right-1 w-4 h-4 rounded-full bg-rose-500 text-white text-[10px] font-bold flex items-center justify-center">
                {unreadCount}
              </span>
            )}
          </button>

          {notifOpen && (
            <div className="absolute right-0 mt-2 w-80 bg-elevated border border-border rounded-xl shadow-2xl z-30 overflow-hidden">
              <div className="px-3.5 py-2.5 border-b border-border flex items-center justify-between">
                <span className="text-xs font-semibold text-white">Live SignalR Activity</span>
                <span className="text-[11px] text-slate-400">{notifications.length} events</span>
              </div>
              <div className="max-h-72 overflow-y-auto divide-y divide-border/60">
                {notifications.length === 0 ? (
                  <div className="p-4 text-xs text-slate-400 text-center">
                    No live events yet. Move a card or trigger a GitHub webhook!
                  </div>
                ) : (
                  notifications.map((n) => (
                    <div key={n.id} className="p-3 hover:bg-surface/60 transition">
                      <div className="flex items-center justify-between gap-2">
                        <span className="text-xs font-semibold text-indigo-300">{n.title}</span>
                        <span className="text-[10px] text-slate-500">
                          {new Date(n.timestamp).toLocaleTimeString()}
                        </span>
                      </div>
                      <p className="text-xs text-slate-300 mt-1">{n.message}</p>
                    </div>
                  ))
                )}
              </div>
            </div>
          )}
        </div>

        {/* New Issue CTA */}
        {project && (
          <button
            type="button"
            onClick={onOpenNewIssue}
            className="flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-xs font-semibold transition shadow shadow-indigo-600/20"
          >
            <Plus className="w-3.5 h-3.5" />
            New Issue
          </button>
        )}
      </div>
    </header>
  );
};
