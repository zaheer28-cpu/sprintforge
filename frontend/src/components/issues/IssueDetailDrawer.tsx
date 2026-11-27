import React, { useEffect, useState } from 'react';
import { Clock, ExternalLink, GitBranch, MessageSquare, Send, Trash2, X } from 'lucide-react';
import { api } from '../../api/client';
import { useAuth } from '../../context/AuthContext';
import type { IssueDetail, IssuePriority, IssueStatus, IssueType, Sprint, WorkspaceMember } from '../../types';
import { Avatar, PriorityBadge, StatusIcon, TypeIcon } from '../ui/Badges';

interface IssueDetailDrawerProps {
  issueId: string;
  sprints: Sprint[];
  members: WorkspaceMember[];
  onClose: () => void;
  onUpdated: () => void;
}

export const IssueDetailDrawer: React.FC<IssueDetailDrawerProps> = ({
  issueId,
  sprints,
  members,
  onClose,
  onUpdated,
}) => {
  const { user } = useAuth();
  const [issue, setIssue] = useState<IssueDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [commentBody, setCommentBody] = useState('');
  const [saving, setSaving] = useState(false);

  const loadIssue = async () => {
    setLoading(true);
    try {
      const detail = await api.issues.get(issueId);
      setIssue(detail);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadIssue();
  }, [issueId]);

  const handleFieldUpdate = async (
    patch: Partial<{
      status: IssueStatus;
      priority: IssuePriority;
      type: IssueType;
      sprintId: string | null;
      assigneeId: string | null;
      storyPoints: number | null;
    }>
  ) => {
    if (!issue) return;
    setSaving(true);
    try {
      await api.issues.update(issue.id, {
        title: issue.title,
        description: issue.description,
        status: patch.status ?? issue.status,
        priority: patch.priority ?? issue.priority,
        type: patch.type ?? issue.type,
        storyPoints: patch.storyPoints !== undefined ? patch.storyPoints : issue.storyPoints,
        labels: issue.labels,
        sprintId: patch.sprintId !== undefined ? patch.sprintId : issue.sprintId,
        assigneeId: patch.assigneeId !== undefined ? patch.assigneeId : issue.assignee?.id ?? null,
      });
      await loadIssue();
      onUpdated();
    } finally {
      setSaving(false);
    }
  };

  const handleAddComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!issue || !commentBody.trim()) return;
    setSaving(true);
    try {
      await api.issues.addComment(issue.id, commentBody);
      setCommentBody('');
      await loadIssue();
      onUpdated();
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    if (!issue) return;
    await api.issues.delete(issue.id);
    onUpdated();
    onClose();
  };

  const canDelete = user?.role === 'Admin' || user?.role === 'ProjectManager';

  return (
    <div className="fixed inset-0 z-50 bg-black/60 backdrop-blur-sm flex justify-end">
      <div className="w-full max-w-2xl bg-surface border-l border-border h-full flex flex-col shadow-2xl">
        {/* Drawer Header */}
        <div className="px-6 py-4 border-b border-border flex items-center justify-between">
          {issue ? (
            <div className="flex items-center gap-2.5">
              <TypeIcon type={issue.type} />
              <span className="font-mono text-sm font-semibold text-indigo-300">{issue.issueKey}</span>
              <StatusIcon status={issue.status} />
              <PriorityBadge priority={issue.priority} />
            </div>
          ) : (
            <span className="text-xs text-slate-400">Loading issue...</span>
          )}
          <div className="flex items-center gap-2">
            {issue && canDelete && (
              <button
                type="button"
                onClick={handleDelete}
                title="Delete issue (Admin/PM)"
                className="p-1.5 rounded-lg text-slate-400 hover:text-rose-300 hover:bg-rose-500/10 transition"
              >
                <Trash2 className="w-4 h-4" />
              </button>
            )}
            <button
              type="button"
              onClick={onClose}
              className="p-1.5 rounded-lg text-slate-400 hover:text-white hover:bg-elevated transition"
            >
              <X className="w-4 h-4" />
            </button>
          </div>
        </div>

        {/* Drawer Body */}
        {loading || !issue ? (
          <div className="p-8 text-sm text-slate-400">Loading issue details...</div>
        ) : (
          <div className="flex-1 overflow-y-auto p-6 space-y-6">
            <div>
              <h2 className="text-lg font-bold text-white mb-2">{issue.title}</h2>
              <p className="text-sm text-slate-300 leading-relaxed whitespace-pre-wrap">
                {issue.description || 'No description provided.'}
              </p>
              {issue.gitHubPrUrl && (
                <a
                  href={issue.gitHubPrUrl}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1.5 mt-3 text-xs text-emerald-300 bg-emerald-500/10 border border-emerald-500/30 px-2.5 py-1 rounded-lg hover:bg-emerald-500/20"
                >
                  <GitBranch className="w-3.5 h-3.5" />
                  Linked GitHub PR
                  <ExternalLink className="w-3 h-3" />
                </a>
              )}
            </div>

            {/* Metadata Controls */}
            <div className="grid grid-cols-2 sm:grid-cols-3 gap-3 p-4 rounded-xl bg-canvas border border-border">
              <div>
                <label className="block text-[11px] font-medium text-slate-400 mb-1">Status</label>
                <select
                  disabled={saving}
                  value={issue.status}
                  onChange={(e) => handleFieldUpdate({ status: e.target.value as IssueStatus })}
                  className="w-full px-2.5 py-1.5 rounded-lg bg-surface border border-border text-xs text-white"
                >
                  <option value="Backlog">Backlog</option>
                  <option value="Todo">Todo</option>
                  <option value="InProgress">InProgress</option>
                  <option value="InReview">InReview</option>
                  <option value="Done">Done</option>
                </select>
              </div>

              <div>
                <label className="block text-[11px] font-medium text-slate-400 mb-1">Priority</label>
                <select
                  disabled={saving}
                  value={issue.priority}
                  onChange={(e) => handleFieldUpdate({ priority: e.target.value as IssuePriority })}
                  className="w-full px-2.5 py-1.5 rounded-lg bg-surface border border-border text-xs text-white"
                >
                  <option value="Low">Low</option>
                  <option value="Medium">Medium</option>
                  <option value="High">High</option>
                  <option value="Urgent">Urgent</option>
                </select>
              </div>

              <div>
                <label className="block text-[11px] font-medium text-slate-400 mb-1">Assignee</label>
                <select
                  disabled={saving}
                  value={issue.assignee?.id || ''}
                  onChange={(e) => handleFieldUpdate({ assigneeId: e.target.value || null })}
                  className="w-full px-2.5 py-1.5 rounded-lg bg-surface border border-border text-xs text-white"
                >
                  <option value="">Unassigned</option>
                  {members.map((m) => (
                    <option key={m.userId} value={m.userId}>
                      {m.fullName}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className="block text-[11px] font-medium text-slate-400 mb-1">Sprint</label>
                <select
                  disabled={saving}
                  value={issue.sprintId || ''}
                  onChange={(e) => handleFieldUpdate({ sprintId: e.target.value || null })}
                  className="w-full px-2.5 py-1.5 rounded-lg bg-surface border border-border text-xs text-white"
                >
                  <option value="">Backlog</option>
                  {sprints.map((s) => (
                    <option key={s.id} value={s.id}>
                      {s.name}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className="block text-[11px] font-medium text-slate-400 mb-1">Story Points</label>
                <input
                  type="number"
                  min={0}
                  max={100}
                  disabled={saving}
                  value={issue.storyPoints ?? ''}
                  onChange={(e) =>
                    handleFieldUpdate({ storyPoints: e.target.value ? Number(e.target.value) : null })
                  }
                  className="w-full px-2.5 py-1.5 rounded-lg bg-surface border border-border text-xs text-white"
                />
              </div>

              <div>
                <label className="block text-[11px] font-medium text-slate-400 mb-1">Reporter</label>
                <div className="flex items-center gap-2 py-1 text-xs text-slate-200">
                  <Avatar name={issue.reporter.fullName} color={issue.reporter.avatarColor} />
                  <span className="truncate">{issue.reporter.fullName}</span>
                </div>
              </div>
            </div>

            {/* Comments */}
            <div>
              <h3 className="text-xs font-semibold uppercase tracking-wider text-slate-400 flex items-center gap-1.5 mb-3">
                <MessageSquare className="w-3.5 h-3.5" />
                Comments ({issue.comments.length})
              </h3>
              <div className="space-y-3 mb-4">
                {issue.comments.map((c) => (
                  <div key={c.id} className="p-3 rounded-xl bg-canvas border border-border">
                    <div className="flex items-center justify-between mb-1.5">
                      <div className="flex items-center gap-2">
                        <Avatar name={c.author.fullName} color={c.author.avatarColor} />
                        <span className="text-xs font-semibold text-slate-200">{c.author.fullName}</span>
                      </div>
                      <span className="text-[11px] text-slate-500">
                        {new Date(c.createdAt).toLocaleString()}
                      </span>
                    </div>
                    <p className="text-xs text-slate-300 whitespace-pre-wrap pl-8">{c.body}</p>
                  </div>
                ))}
              </div>

              <form onSubmit={handleAddComment} className="flex gap-2">
                <input
                  type="text"
                  value={commentBody}
                  onChange={(e) => setCommentBody(e.target.value)}
                  placeholder="Write a comment..."
                  className="flex-1 px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white focus:outline-none focus:border-indigo-500"
                />
                <button
                  type="submit"
                  disabled={saving || !commentBody.trim()}
                  className="px-3.5 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-500 disabled:opacity-40 text-white text-xs font-semibold flex items-center gap-1.5"
                >
                  <Send className="w-3.5 h-3.5" />
                  Comment
                </button>
              </form>
            </div>

            {/* Activity Timeline */}
            <div>
              <h3 className="text-xs font-semibold uppercase tracking-wider text-slate-400 flex items-center gap-1.5 mb-3">
                <Clock className="w-3.5 h-3.5" />
                Audit & Activity Timeline
              </h3>
              <div className="space-y-2">
                {issue.activities.map((a) => (
                  <div
                    key={a.id}
                    className="flex items-start justify-between gap-3 text-xs p-2.5 rounded-lg bg-canvas/60 border border-border/60"
                  >
                    <div>
                      <span className="font-semibold text-indigo-300">{a.actorName}</span>{' '}
                      <span className="text-slate-300">{a.details}</span>
                    </div>
                    <span className="text-[10px] text-slate-500 shrink-0">
                      {new Date(a.createdAt).toLocaleTimeString()}
                    </span>
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
};
