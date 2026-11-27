import React from 'react';
import {
  AlertCircle,
  ArrowDown,
  ArrowUp,
  Bug,
  CheckCircle2,
  Circle,
  Clock,
  Eye,
  Flame,
  Layers,
  Minus,
  Sparkles,
  Zap,
} from 'lucide-react';
import type { IssuePriority, IssueStatus, IssueType, WorkspaceRole } from '../../types';

export const RoleBadge: React.FC<{ role: WorkspaceRole }> = ({ role }) => {
  const styles: Record<WorkspaceRole, string> = {
    Admin: 'bg-indigo-500/15 text-indigo-300 border-indigo-500/30',
    ProjectManager: 'bg-sky-500/15 text-sky-300 border-sky-500/30',
    Developer: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30',
  };

  return (
    <span className={`inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-medium border ${styles[role]}`}>
      {role === 'ProjectManager' ? 'PM' : role}
    </span>
  );
};

export const PriorityBadge: React.FC<{ priority: IssuePriority }> = ({ priority }) => {
  const map: Record<IssuePriority, { cls: string; icon: React.ReactNode }> = {
    Urgent: {
      cls: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
      icon: <Flame className="w-3 h-3 text-rose-400" />,
    },
    High: {
      cls: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
      icon: <ArrowUp className="w-3 h-3 text-amber-400" />,
    },
    Medium: {
      cls: 'bg-slate-500/15 text-slate-300 border-slate-600/40',
      icon: <Minus className="w-3 h-3 text-slate-400" />,
    },
    Low: {
      cls: 'bg-emerald-500/10 text-emerald-300 border-emerald-500/20',
      icon: <ArrowDown className="w-3 h-3 text-emerald-400" />,
    },
  };

  const cfg = map[priority] || map.Medium;
  return (
    <span className={`inline-flex items-center gap-1 px-1.5 py-0.5 rounded text-[11px] font-medium border ${cfg.cls}`}>
      {cfg.icon}
      {priority}
    </span>
  );
};

export const TypeIcon: React.FC<{ type: IssueType }> = ({ type }) => {
  switch (type) {
    case 'Bug':
      return <Bug className="w-3.5 h-3.5 text-rose-400 shrink-0" />;
    case 'Story':
      return <Sparkles className="w-3.5 h-3.5 text-emerald-400 shrink-0" />;
    case 'Epic':
      return <Zap className="w-3.5 h-3.5 text-violet-400 shrink-0" />;
    default:
      return <Layers className="w-3.5 h-3.5 text-sky-400 shrink-0" />;
  }
};

export const StatusIcon: React.FC<{ status: IssueStatus }> = ({ status }) => {
  switch (status) {
    case 'Backlog':
      return <Circle className="w-3.5 h-3.5 text-slate-400" />;
    case 'Todo':
      return <AlertCircle className="w-3.5 h-3.5 text-sky-400" />;
    case 'InProgress':
      return <Clock className="w-3.5 h-3.5 text-amber-400" />;
    case 'InReview':
      return <Eye className="w-3.5 h-3.5 text-violet-400" />;
    case 'Done':
      return <CheckCircle2 className="w-3.5 h-3.5 text-emerald-400" />;
  }
};

export const Avatar: React.FC<{ name: string; color?: string; size?: 'sm' | 'md' }> = ({
  name,
  color = '#6366f1',
  size = 'sm',
}) => {
  const initials = name
    .split(' ')
    .map((p) => p[0])
    .join('')
    .slice(0, 2)
    .toUpperCase();

  const dims = size === 'sm' ? 'w-6 h-6 text-[10px]' : 'w-8 h-8 text-xs';
  return (
    <span
      title={name}
      style={{ backgroundColor: color }}
      className={`${dims} rounded-full inline-flex items-center justify-center font-semibold text-white shrink-0 ring-2 ring-surface`}
    >
      {initials}
    </span>
  );
};
