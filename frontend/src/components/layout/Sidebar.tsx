import React, { useState } from 'react';
import {
  Building2,
  ChevronDown,
  FolderKanban,
  GitBranch,
  Kanban,
  Layers,
  LogOut,
  Plus,
  Terminal,
  Users,
} from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import type { Project } from '../../types';
import { Avatar, RoleBadge } from '../ui/Badges';

export type ActiveTab = 'board' | 'backlog' | 'team' | 'webhooks';

interface SidebarProps {
  projects: Project[];
  selectedProjectId: string | null;
  onSelectProject: (id: string) => void;
  activeTab: ActiveTab;
  onSelectTab: (tab: ActiveTab) => void;
  onOpenNewProject: () => void;
  onOpenNewWorkspace: () => void;
}

export const Sidebar: React.FC<SidebarProps> = ({
  projects,
  selectedProjectId,
  onSelectProject,
  activeTab,
  onSelectTab,
  onOpenNewProject,
  onOpenNewWorkspace,
}) => {
  const { user, switchWorkspace, logout } = useAuth();
  const [wsOpen, setWsOpen] = useState(false);

  if (!user) return null;

  const activeWs = user.workspaces.find((w) => w.workspaceId === user.activeWorkspaceId);
  const canCreateProject = user.role === 'Admin' || user.role === 'ProjectManager';

  return (
    <aside className="w-64 bg-surface border-r border-border flex flex-col shrink-0 h-screen sticky top-0">
      {/* Brand + Workspace Switcher */}
      <div className="p-3.5 border-b border-border">
        <div className="flex items-center gap-2.5 px-1.5 mb-3">
          <div className="w-7 h-7 rounded-lg bg-indigo-600 flex items-center justify-center shadow shadow-indigo-600/30">
            <Terminal className="w-4 h-4 text-white" />
          </div>
          <span className="font-bold text-sm tracking-tight text-white">SprintForge</span>
          <span className="ml-auto text-[10px] font-mono text-slate-500">v1.0</span>
        </div>

        <div className="relative">
          <button
            type="button"
            onClick={() => setWsOpen((o) => !o)}
            className="w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg bg-elevated hover:bg-slate-800/80 border border-border transition text-left"
          >
            <div className="flex items-center gap-2 min-w-0">
              <Building2 className="w-4 h-4 text-indigo-400 shrink-0" />
              <div className="min-w-0">
                <div className="text-xs font-semibold text-slate-100 truncate">
                  {activeWs?.name || 'Workspace'}
                </div>
                <div className="flex items-center gap-1.5 mt-0.5">
                  <RoleBadge role={user.role} />
                </div>
              </div>
            </div>
            <ChevronDown className="w-3.5 h-3.5 text-slate-400 shrink-0" />
          </button>

          {wsOpen && (
            <div className="absolute left-0 right-0 mt-1.5 bg-elevated border border-border rounded-xl shadow-2xl z-30 p-1.5 space-y-1">
              <div className="px-2 py-1 text-[10px] font-semibold uppercase tracking-wider text-slate-500">
                Switch Organization
              </div>
              {user.workspaces.map((w) => (
                <button
                  key={w.workspaceId}
                  type="button"
                  onClick={async () => {
                    setWsOpen(false);
                    if (w.workspaceId !== user.activeWorkspaceId) {
                      await switchWorkspace(w.workspaceId);
                    }
                  }}
                  className={`w-full flex items-center justify-between px-2.5 py-1.5 rounded-lg text-xs transition ${
                    w.workspaceId === user.activeWorkspaceId
                      ? 'bg-indigo-600/20 text-indigo-200 border border-indigo-500/30'
                      : 'text-slate-300 hover:bg-surface'
                  }`}
                >
                  <span className="truncate font-medium">{w.name}</span>
                  <RoleBadge role={w.role} />
                </button>
              ))}
              <div className="border-t border-border pt-1 mt-1">
                <button
                  type="button"
                  onClick={() => {
                    setWsOpen(false);
                    onOpenNewWorkspace();
                  }}
                  className="w-full flex items-center gap-2 px-2.5 py-1.5 rounded-lg text-xs text-indigo-300 hover:bg-surface transition"
                >
                  <Plus className="w-3.5 h-3.5" />
                  Create New Workspace
                </button>
              </div>
            </div>
          )}
        </div>
      </div>

      {/* Navigation */}
      <div className="p-3 space-y-1">
        <div className="px-2 pb-1 text-[10px] font-semibold uppercase tracking-wider text-slate-500">
          Workspace Views
        </div>
        {[
          { id: 'board' as ActiveTab, label: 'Kanban Board', icon: Kanban },
          { id: 'backlog' as ActiveTab, label: 'Sprints & Backlog', icon: Layers },
          { id: 'team' as ActiveTab, label: 'Team & RBAC', icon: Users },
          { id: 'webhooks' as ActiveTab, label: 'GitHub Webhooks', icon: GitBranch },
        ].map((item) => (
          <button
            key={item.id}
            type="button"
            onClick={() => onSelectTab(item.id)}
            className={`w-full flex items-center gap-2.5 px-2.5 py-2 rounded-lg text-xs font-medium transition ${
              activeTab === item.id
                ? 'bg-indigo-600/20 text-indigo-200 border border-indigo-500/30'
                : 'text-slate-400 hover:text-slate-100 hover:bg-elevated/60 border border-transparent'
            }`}
          >
            <item.icon className="w-4 h-4 shrink-0" />
            {item.label}
          </button>
        ))}
      </div>

      {/* Projects */}
      <div className="p-3 flex-1 overflow-y-auto border-t border-border/60">
        <div className="flex items-center justify-between px-2 pb-2">
          <span className="text-[10px] font-semibold uppercase tracking-wider text-slate-500">
            Projects ({projects.length})
          </span>
          {canCreateProject && (
            <button
              type="button"
              onClick={onOpenNewProject}
              title="Create Project"
              className="p-1 rounded hover:bg-elevated text-slate-400 hover:text-white transition"
            >
              <Plus className="w-3.5 h-3.5" />
            </button>
          )}
        </div>

        <div className="space-y-1">
          {projects.map((p) => (
            <button
              key={p.id}
              type="button"
              onClick={() => {
                onSelectProject(p.id);
                if (activeTab === 'team' || activeTab === 'webhooks') {
                  onSelectTab('board');
                }
              }}
              className={`w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg text-xs transition ${
                selectedProjectId === p.id
                  ? 'bg-elevated text-white border border-border'
                  : 'text-slate-400 hover:text-slate-200 hover:bg-elevated/40 border border-transparent'
              }`}
            >
              <div className="flex items-center gap-2 min-w-0">
                <FolderKanban className="w-3.5 h-3.5 text-indigo-400 shrink-0" />
                <span className="truncate font-medium">{p.name}</span>
              </div>
              <span className="font-mono text-[10px] px-1.5 py-0.5 rounded bg-canvas text-slate-400 shrink-0">
                {p.key}
              </span>
            </button>
          ))}
        </div>
      </div>

      {/* User Footer */}
      <div className="p-3 border-t border-border flex items-center gap-2.5 bg-canvas/40">
        <Avatar name={user.fullName} color={user.avatarColor} size="md" />
        <div className="min-w-0 flex-1">
          <div className="text-xs font-semibold text-slate-100 truncate">{user.fullName}</div>
          <div className="text-[11px] text-slate-400 truncate">{user.email}</div>
        </div>
        <button
          type="button"
          onClick={logout}
          title="Sign out"
          className="p-1.5 rounded-lg text-slate-400 hover:text-rose-300 hover:bg-rose-500/10 transition"
        >
          <LogOut className="w-4 h-4" />
        </button>
      </div>
    </aside>
  );
};
