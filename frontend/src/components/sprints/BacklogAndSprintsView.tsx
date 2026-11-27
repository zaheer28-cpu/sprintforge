import React, { useState } from 'react';
import { Calendar, CheckCircle2, Play, Plus, Target } from 'lucide-react';
import { api } from '../../api/client';
import { useAuth } from '../../context/AuthContext';
import type { Issue, Project, Sprint } from '../../types';
import { PriorityBadge, StatusIcon, TypeIcon } from '../ui/Badges';

interface BacklogAndSprintsViewProps {
  project: Project;
  sprints: Sprint[];
  issues: Issue[];
  onRefresh: () => Promise<void>;
  onSelectIssue: (issueId: string) => void;
}

export const BacklogAndSprintsView: React.FC<BacklogAndSprintsViewProps> = ({
  project,
  sprints,
  issues,
  onRefresh,
  onSelectIssue,
}) => {
  const { user } = useAuth();
  const [name, setName] = useState('');
  const [goal, setGoal] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const canManageSprints = user?.role === 'Admin' || user?.role === 'ProjectManager';

  const handleCreateSprint = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await api.sprints.create(project.id, { name, goal: goal || undefined });
      setName('');
      setGoal('');
      await onRefresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create sprint');
    } finally {
      setBusy(false);
    }
  };

  const handleStart = async (sprintId: string) => {
    setError(null);
    try {
      await api.sprints.start(sprintId);
      await onRefresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not start sprint');
    }
  };

  const handleComplete = async (sprintId: string) => {
    setError(null);
    try {
      await api.sprints.complete(sprintId, null);
      await onRefresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not complete sprint');
    }
  };

  const activeSprint = sprints.find((s) => s.status === 'Active');
  const backlogIssues = issues.filter((i) => !i.sprintId);

  return (
    <div className="p-6 max-w-5xl mx-auto space-y-6">
      {error && (
        <div className="p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs">
          {error}
        </div>
      )}

      {/* Create Sprint Form (Admin / PM) */}
      <div className="bg-surface border border-border rounded-2xl p-5">
        <div className="flex items-center justify-between mb-3">
          <div>
            <h2 className="text-sm font-semibold text-white">Sprint Planning · {project.name}</h2>
            <p className="text-xs text-slate-400">
              Plan iterations, start active sprint, and automatically roll over unfinished issues.
            </p>
          </div>
          {!canManageSprints && (
            <span className="text-[11px] px-2.5 py-1 rounded-lg bg-amber-500/10 border border-amber-500/30 text-amber-300">
              Admin or ProjectManager role required to manage sprints
            </span>
          )}
        </div>

        {canManageSprints && (
          <form onSubmit={handleCreateSprint} className="grid sm:grid-cols-3 gap-3 mt-4">
            <input
              type="text"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Sprint name (e.g., Sprint 16)"
              className="px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white"
            />
            <input
              type="text"
              value={goal}
              onChange={(e) => setGoal(e.target.value)}
              placeholder="Sprint goal (optional)"
              className="px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white"
            />
            <button
              type="submit"
              disabled={busy}
              className="px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-xs font-semibold flex items-center justify-center gap-1.5"
            >
              <Plus className="w-3.5 h-3.5" />
              Create Sprint
            </button>
          </form>
        )}
      </div>

      {/* Sprints List */}
      <div className="space-y-4">
        {sprints.map((sprint) => {
          const sprintIssues = issues.filter((i) => i.sprintId === sprint.id);
          const pct = sprint.totalIssues > 0 ? Math.round((sprint.completedIssues / sprint.totalIssues) * 100) : 0;

          return (
            <div key={sprint.id} className="bg-surface border border-border rounded-2xl overflow-hidden">
              <div className="px-5 py-4 border-b border-border flex flex-wrap items-center justify-between gap-3">
                <div>
                  <div className="flex items-center gap-2.5">
                    <h3 className="text-sm font-semibold text-white">{sprint.name}</h3>
                    <span
                      className={`text-[10px] px-2 py-0.5 rounded-full font-semibold border ${
                        sprint.status === 'Active'
                          ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30'
                          : sprint.status === 'Planned'
                          ? 'bg-sky-500/15 text-sky-300 border-sky-500/30'
                          : 'bg-slate-600/20 text-slate-400 border-slate-600/30'
                      }`}
                    >
                      {sprint.status}
                    </span>
                  </div>
                  {sprint.goal && (
                    <p className="text-xs text-slate-400 flex items-center gap-1.5 mt-1">
                      <Target className="w-3.5 h-3.5 text-indigo-400" />
                      {sprint.goal}
                    </p>
                  )}
                </div>

                <div className="flex items-center gap-3">
                  <div className="text-right">
                    <div className="text-xs font-mono text-slate-200">
                      {sprint.completedIssues}/{sprint.totalIssues} done ({pct}%)
                    </div>
                    <div className="text-[11px] text-slate-500 flex items-center gap-1 justify-end">
                      <Calendar className="w-3 h-3" />
                      {sprint.completedStoryPoints}/{sprint.totalStoryPoints} pts
                    </div>
                  </div>

                  {canManageSprints && sprint.status === 'Planned' && (
                    <button
                      type="button"
                      onClick={() => handleStart(sprint.id)}
                      className="px-3 py-1.5 rounded-lg bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-semibold flex items-center gap-1"
                    >
                      <Play className="w-3 h-3" />
                      Start Sprint
                    </button>
                  )}

                  {canManageSprints && sprint.status === 'Active' && (
                    <button
                      type="button"
                      onClick={() => handleComplete(sprint.id)}
                      className="px-3 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-xs font-semibold flex items-center gap-1"
                    >
                      <CheckCircle2 className="w-3.5 h-3.5" />
                      Complete Sprint
                    </button>
                  )}
                </div>
              </div>

              <div className="divide-y divide-border/60">
                {sprintIssues.length === 0 ? (
                  <div className="p-4 text-xs text-slate-500">No issues assigned to this sprint yet.</div>
                ) : (
                  sprintIssues.map((issue) => (
                    <div
                      key={issue.id}
                      onClick={() => onSelectIssue(issue.id)}
                      className="px-5 py-2.5 flex items-center justify-between gap-3 hover:bg-elevated/60 cursor-pointer"
                    >
                      <div className="flex items-center gap-2.5 min-w-0">
                        <TypeIcon type={issue.type} />
                        <span className="font-mono text-xs text-slate-400 shrink-0">{issue.issueKey}</span>
                        <span className="text-xs text-slate-200 truncate">{issue.title}</span>
                      </div>
                      <div className="flex items-center gap-2.5 shrink-0">
                        <PriorityBadge priority={issue.priority} />
                        <span className="inline-flex items-center gap-1 text-[11px] text-slate-300 w-24">
                          <StatusIcon status={issue.status} />
                          {issue.status}
                        </span>
                      </div>
                    </div>
                  ))
                )}
              </div>
            </div>
          );
        })}
      </div>

      {/* Unassigned Backlog */}
      <div className="bg-surface border border-border rounded-2xl overflow-hidden">
        <div className="px-5 py-3.5 border-b border-border flex items-center justify-between">
          <h3 className="text-sm font-semibold text-white">Product Backlog ({backlogIssues.length})</h3>
        </div>
        <div className="divide-y divide-border/60">
          {backlogIssues.length === 0 ? (
            <div className="p-4 text-xs text-slate-500">Backlog is empty.</div>
          ) : (
            backlogIssues.map((issue) => (
              <div
                key={issue.id}
                className="px-5 py-2.5 flex items-center justify-between gap-3 hover:bg-elevated/60"
              >
                <div
                  onClick={() => onSelectIssue(issue.id)}
                  className="flex items-center gap-2.5 min-w-0 cursor-pointer flex-1"
                >
                  <TypeIcon type={issue.type} />
                  <span className="font-mono text-xs text-slate-400">{issue.issueKey}</span>
                  <span className="text-xs text-slate-200 truncate">{issue.title}</span>
                </div>
                <div className="flex items-center gap-2">
                  <PriorityBadge priority={issue.priority} />
                  {activeSprint && (
                    <button
                      type="button"
                      onClick={async () => {
                        await api.issues.updateStatus(issue.id, 'Todo', undefined, activeSprint.id);
                        await onRefresh();
                      }}
                      className="text-[11px] px-2.5 py-1 rounded bg-indigo-600/20 text-indigo-300 border border-indigo-500/30 hover:bg-indigo-600/30"
                    >
                      Move to {activeSprint.name}
                    </button>
                  )}
                </div>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
};
