import React, { useState } from 'react';
import {
  ChevronLeft,
  ChevronRight,
  GitPullRequest,
  GripVertical,
  MessageSquare,
  Plus,
  Search,
  SlidersHorizontal,
} from 'lucide-react';
import type { Issue, IssueStatus, PagedResult, Sprint, WorkspaceMember } from '../../types';
import { Avatar, PriorityBadge, StatusIcon, TypeIcon } from '../ui/Badges';

const COLUMNS: { key: IssueStatus; label: string; accent: string }[] = [
  { key: 'Backlog', label: 'Backlog', accent: 'border-slate-600/40' },
  { key: 'Todo', label: 'To Do', accent: 'border-sky-500/40' },
  { key: 'InProgress', label: 'In Progress', accent: 'border-amber-500/40' },
  { key: 'InReview', label: 'In Review', accent: 'border-violet-500/40' },
  { key: 'Done', label: 'Done', accent: 'border-emerald-500/40' },
];

export interface BoardFilters {
  search: string;
  status: string;
  priority: string;
  assigneeId: string;
  sprintId: string;
  sortBy: string;
  sortDir: 'asc' | 'desc';
  page: number;
  pageSize: number;
}

interface KanbanBoardProps {
  pagedResult: PagedResult<Issue>;
  sprints: Sprint[];
  members: WorkspaceMember[];
  filters: BoardFilters;
  loading: boolean;
  onChangeFilters: (next: Partial<BoardFilters>) => void;
  onMoveIssue: (issue: Issue, newStatus: IssueStatus) => Promise<void>;
  onSelectIssue: (issueId: string) => void;
  onQuickCreate: (status: IssueStatus) => void;
}

export const KanbanBoard: React.FC<KanbanBoardProps> = ({
  pagedResult,
  sprints,
  members,
  filters,
  loading,
  onChangeFilters,
  onMoveIssue,
  onSelectIssue,
  onQuickCreate,
}) => {
  const [draggedIssueId, setDraggedIssueId] = useState<string | null>(null);
  const [dragOverColumn, setDragOverColumn] = useState<IssueStatus | null>(null);

  const issues = pagedResult.items;

  const handleDrop = async (targetStatus: IssueStatus) => {
    setDragOverColumn(null);
    if (!draggedIssueId) return;
    const dragged = issues.find((i) => i.id === draggedIssueId);
    setDraggedIssueId(null);
    if (!dragged || dragged.status === targetStatus) return;
    await onMoveIssue(dragged, targetStatus);
  };

  return (
    <div className="flex flex-col h-full">
      {/* Server-side Filter, Sort & Pagination Toolbar */}
      <div className="px-6 py-3.5 border-b border-border bg-surface/40 flex flex-wrap items-center gap-2.5">
        <div className="relative flex-1 min-w-[200px] max-w-xs">
          <Search className="w-3.5 h-3.5 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
          <input
            type="text"
            value={filters.search}
            onChange={(e) => onChangeFilters({ search: e.target.value, page: 1 })}
            placeholder="Search key, title, description..."
            className="w-full pl-8 pr-3 py-1.5 rounded-lg bg-canvas border border-border text-xs text-white placeholder-slate-500 focus:outline-none focus:border-indigo-500"
          />
        </div>

        <select
          value={filters.sprintId}
          onChange={(e) => onChangeFilters({ sprintId: e.target.value, page: 1 })}
          className="px-2.5 py-1.5 rounded-lg bg-canvas border border-border text-xs text-slate-200"
        >
          <option value="">All Sprints & Backlog</option>
          {sprints.map((s) => (
            <option key={s.id} value={s.id}>
              {s.name} ({s.status})
            </option>
          ))}
        </select>

        <select
          value={filters.assigneeId}
          onChange={(e) => onChangeFilters({ assigneeId: e.target.value, page: 1 })}
          className="px-2.5 py-1.5 rounded-lg bg-canvas border border-border text-xs text-slate-200"
        >
          <option value="">All Assignees</option>
          {members.map((m) => (
            <option key={m.userId} value={m.userId}>
              {m.fullName}
            </option>
          ))}
        </select>

        <select
          value={filters.priority}
          onChange={(e) => onChangeFilters({ priority: e.target.value, page: 1 })}
          className="px-2.5 py-1.5 rounded-lg bg-canvas border border-border text-xs text-slate-200"
        >
          <option value="">Any Priority</option>
          <option value="Urgent">Urgent</option>
          <option value="High">High</option>
          <option value="Medium">Medium</option>
          <option value="Low">Low</option>
        </select>

        <div className="flex items-center gap-1.5 ml-auto">
          <SlidersHorizontal className="w-3.5 h-3.5 text-slate-400" />
          <select
            value={`${filters.sortBy}:${filters.sortDir}`}
            onChange={(e) => {
              const [sortBy, sortDir] = e.target.value.split(':') as [string, 'asc' | 'desc'];
              onChangeFilters({ sortBy, sortDir, page: 1 });
            }}
            className="px-2.5 py-1.5 rounded-lg bg-canvas border border-border text-xs text-slate-200"
          >
            <option value="position:asc">Board Order</option>
            <option value="priority:desc">Highest Priority</option>
            <option value="issuenumber:desc">Newest Key</option>
            <option value="updatedat:desc">Recently Updated</option>
          </select>

          <div className="flex items-center gap-1 pl-2 border-l border-border text-xs text-slate-400">
            <span>
              {pagedResult.totalCount} issues · p{pagedResult.page}/{Math.max(1, pagedResult.totalPages)}
            </span>
            <button
              type="button"
              disabled={!pagedResult.hasPreviousPage}
              onClick={() => onChangeFilters({ page: filters.page - 1 })}
              className="p-1 rounded bg-canvas border border-border disabled:opacity-30 hover:text-white"
            >
              <ChevronLeft className="w-3.5 h-3.5" />
            </button>
            <button
              type="button"
              disabled={!pagedResult.hasNextPage}
              onClick={() => onChangeFilters({ page: filters.page + 1 })}
              className="p-1 rounded bg-canvas border border-border disabled:opacity-30 hover:text-white"
            >
              <ChevronRight className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>
      </div>

      {/* Kanban Columns */}
      <div className="flex-1 overflow-x-auto p-5">
        <div className="grid grid-cols-5 gap-4 min-w-[1120px] h-full">
          {COLUMNS.map((col) => {
            const colIssues = issues.filter((i) => i.status === col.key);
            const totalPoints = colIssues.reduce((sum, i) => sum + (i.storyPoints || 0), 0);
            const isDropTarget = dragOverColumn === col.key;

            return (
              <div
                key={col.key}
                onDragOver={(e) => {
                  e.preventDefault();
                  setDragOverColumn(col.key);
                }}
                onDragLeave={() => setDragOverColumn((prev) => (prev === col.key ? null : prev))}
                onDrop={() => handleDrop(col.key)}
                className={`flex flex-col rounded-xl bg-surface/70 border transition-colors min-h-[540px] ${
                  isDropTarget ? 'border-indigo-500 bg-indigo-950/20' : 'border-border'
                }`}
              >
                <div className={`px-3.5 py-2.5 border-b ${col.accent} flex items-center justify-between`}>
                  <div className="flex items-center gap-2">
                    <StatusIcon status={col.key} />
                    <span className="text-xs font-semibold text-slate-100">{col.label}</span>
                    <span className="text-[11px] font-mono px-1.5 py-0.2 rounded-full bg-canvas text-slate-400">
                      {colIssues.length}
                    </span>
                  </div>
                  <div className="flex items-center gap-1.5">
                    {totalPoints > 0 && (
                      <span className="text-[10px] font-mono text-slate-500">{totalPoints} pts</span>
                    )}
                    <button
                      type="button"
                      onClick={() => onQuickCreate(col.key)}
                      title={`Add issue to ${col.label}`}
                      className="p-1 rounded hover:bg-elevated text-slate-400 hover:text-white transition"
                    >
                      <Plus className="w-3.5 h-3.5" />
                    </button>
                  </div>
                </div>

                <div className="p-2.5 space-y-2.5 flex-1 overflow-y-auto">
                  {loading && colIssues.length === 0 ? (
                    <div className="text-[11px] text-slate-500 text-center py-6">Loading...</div>
                  ) : colIssues.length === 0 ? (
                    <div className="text-[11px] text-slate-600 text-center py-10 border border-dashed border-border/50 rounded-lg">
                      Drop ticket here
                    </div>
                  ) : (
                    colIssues.map((issue) => (
                      <div
                        key={issue.id}
                        draggable
                        onDragStart={() => setDraggedIssueId(issue.id)}
                        onDragEnd={() => {
                          setDraggedIssueId(null);
                          setDragOverColumn(null);
                        }}
                        onClick={() => onSelectIssue(issue.id)}
                        className={`group p-3 rounded-xl bg-elevated border border-border hover:border-indigo-500/50 cursor-pointer transition shadow-sm ${
                          draggedIssueId === issue.id ? 'opacity-40' : ''
                        }`}
                      >
                        <div className="flex items-center justify-between gap-2 mb-1.5">
                          <div className="flex items-center gap-1.5">
                            <GripVertical className="w-3 h-3 text-slate-600 group-hover:text-slate-400 cursor-grab" />
                            <TypeIcon type={issue.type} />
                            <span className="font-mono text-[11px] font-medium text-slate-400">
                              {issue.issueKey}
                            </span>
                          </div>
                          {issue.storyPoints !== null && issue.storyPoints !== undefined && (
                            <span className="text-[10px] font-mono px-1.5 py-0.5 rounded bg-canvas text-slate-300 border border-border">
                              {issue.storyPoints}p
                            </span>
                          )}
                        </div>

                        <h3 className="text-xs font-medium text-slate-100 leading-snug line-clamp-2 mb-2.5">
                          {issue.title}
                        </h3>

                        {issue.labels.length > 0 && (
                          <div className="flex flex-wrap gap-1 mb-2.5">
                            {issue.labels.slice(0, 3).map((label) => (
                              <span
                                key={label}
                                className="text-[10px] px-1.5 py-0.5 rounded bg-indigo-500/10 text-indigo-300 border border-indigo-500/20"
                              >
                                {label}
                              </span>
                            ))}
                          </div>
                        )}

                        <div className="flex items-center justify-between gap-2 pt-1.5 border-t border-border/50">
                          <div className="flex items-center gap-1.5">
                            <PriorityBadge priority={issue.priority} />
                            {issue.gitHubPrUrl && (
                              <span title="Linked GitHub PR" className="text-emerald-400">
                                <GitPullRequest className="w-3.5 h-3.5" />
                              </span>
                            )}
                          </div>

                          <div className="flex items-center gap-2">
                            {issue.commentCount > 0 && (
                              <span className="inline-flex items-center gap-1 text-[11px] text-slate-400">
                                <MessageSquare className="w-3 h-3" />
                                {issue.commentCount}
                              </span>
                            )}
                            {issue.assignee ? (
                              <Avatar name={issue.assignee.fullName} color={issue.assignee.avatarColor} />
                            ) : (
                              <span className="w-6 h-6 rounded-full border border-dashed border-slate-600 inline-flex items-center justify-center text-[10px] text-slate-500">
                                ?
                              </span>
                            )}
                          </div>
                        </div>
                      </div>
                    ))
                  )}
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
};
