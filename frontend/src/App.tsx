import React, { useCallback, useEffect, useState } from 'react';
import { AuthProvider, useAuth } from './context/AuthContext';
import { SignalRProvider, useSignalR } from './context/SignalRContext';
import { api } from './api/client';
import type { Issue, IssueStatus, PagedResult, Project, Sprint, WorkspaceMember } from './types';
import { LoginPage } from './pages/LoginPage';
import { Sidebar, type ActiveTab } from './components/layout/Sidebar';
import { TopBar } from './components/layout/TopBar';
import { KanbanBoard, type BoardFilters } from './components/kanban/KanbanBoard';
import { CreateIssueModal } from './components/issues/CreateIssueModal';
import { IssueDetailDrawer } from './components/issues/IssueDetailDrawer';
import { BacklogAndSprintsView } from './components/sprints/BacklogAndSprintsView';
import { TeamSettingsView } from './components/workspaces/TeamSettingsView';
import { GitHubWebhookView } from './components/webhooks/GitHubWebhookView';
import { CreateProjectModal, CreateWorkspaceModal } from './components/modals/CreateProjectAndWorkspaceModals';

const EMPTY_PAGED: PagedResult<Issue> = {
  items: [],
  totalCount: 0,
  page: 1,
  pageSize: 50,
  totalPages: 0,
  hasPreviousPage: false,
  hasNextPage: false,
};

const WorkspaceShell: React.FC = () => {
  const { user, loading: authLoading, switchWorkspace } = useAuth();
  const { joinProjectBoard, leaveProjectBoard, subscribeBoardEvents, notifications } = useSignalR();

  const [projects, setProjects] = useState<Project[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string | null>(null);
  const [members, setMembers] = useState<WorkspaceMember[]>([]);
  const [sprints, setSprints] = useState<Sprint[]>([]);
  const [pagedIssues, setPagedIssues] = useState<PagedResult<Issue>>(EMPTY_PAGED);
  const [cacheStatus, setCacheStatus] = useState<string>('MISS');
  const [loadingIssues, setLoadingIssues] = useState(false);

  const [activeTab, setActiveTab] = useState<ActiveTab>('board');
  const [filters, setFilters] = useState<BoardFilters>({
    search: '',
    status: '',
    priority: '',
    assigneeId: '',
    sprintId: '',
    sortBy: 'position',
    sortDir: 'asc',
    page: 1,
    pageSize: 50,
  });

  const [selectedIssueId, setSelectedIssueId] = useState<string | null>(null);
  const [createIssueDefaultStatus, setCreateIssueDefaultStatus] = useState<IssueStatus | null>(null);
  const [showCreateProject, setShowCreateProject] = useState(false);
  const [showCreateWorkspace, setShowCreateWorkspace] = useState(false);
  const [toast, setToast] = useState<{ title: string; message: string } | null>(null);

  // Show subtle live SignalR toast on new notifications
  useEffect(() => {
    if (notifications.length > 0 && !notifications[0].read) {
      setToast({ title: notifications[0].title, message: notifications[0].message });
      const timer = setTimeout(() => setToast(null), 4000);
      return () => clearTimeout(timer);
    }
  }, [notifications[0]?.id]);

  // Load workspace projects & members when workspace switches
  const loadWorkspaceData = useCallback(async () => {
    if (!user) return;
    const [projList, memberList] = await Promise.all([
      api.projects.list(),
      api.workspaces.members(user.activeWorkspaceId),
    ]);
    setProjects(projList);
    setMembers(memberList);
    setSelectedProjectId((prev) =>
      prev && projList.some((p) => p.id === prev) ? prev : projList[0]?.id ?? null
    );
  }, [user?.activeWorkspaceId]);

  useEffect(() => {
    if (user) {
      setProjects([]);
      setSelectedProjectId(null);
      setSprints([]);
      setPagedIssues(EMPTY_PAGED);
      setFilters({
        search: '',
        status: '',
        priority: '',
        assigneeId: '',
        sprintId: '',
        sortBy: 'position',
        sortDir: 'asc',
        page: 1,
        pageSize: 50,
      });
      loadWorkspaceData();
    }
  }, [user?.activeWorkspaceId, loadWorkspaceData]);

  // Only consider a project active if it belongs to the currently loaded workspace projects.
  const activeProject = projects.find((p) => p.id === selectedProjectId) ?? null;
  const activeProjectId = activeProject?.id ?? null;

  // Load sprints & issues for selected project
  const loadProjectBoard = useCallback(async () => {
    if (!activeProjectId) {
      setSprints([]);
      setPagedIssues(EMPTY_PAGED);
      return;
    }
    setLoadingIssues(true);
    try {
      const [sprintList, issueRes] = await Promise.all([
        api.sprints.list(activeProjectId),
        api.issues.list(activeProjectId, {
          search: filters.search || undefined,
          status: filters.status || undefined,
          priority: filters.priority || undefined,
          assigneeId: filters.assigneeId || undefined,
          sprintId: filters.sprintId || undefined,
          sortBy: filters.sortBy,
          sortDir: filters.sortDir,
          page: filters.page,
          pageSize: filters.pageSize,
        }),
      ]);
      setSprints(sprintList);
      setPagedIssues(issueRes.result);
      setCacheStatus(issueRes.cacheStatus);
    } finally {
      setLoadingIssues(false);
    }
  }, [activeProjectId, filters]);

  useEffect(() => {
    loadProjectBoard();
  }, [loadProjectBoard]);

  // Join SignalR project board group and react to real-time updates
  useEffect(() => {
    if (!activeProjectId) return;
    joinProjectBoard(activeProjectId).catch(() => {});

    const unsubscribe = subscribeBoardEvents({
      onIssueCreated: (issue) => {
        if (issue.projectId === activeProjectId) {
          setPagedIssues((prev) => {
            if (prev.items.some((i) => i.id === issue.id)) return prev;
            return { ...prev, items: [...prev.items, issue], totalCount: prev.totalCount + 1 };
          });
        }
      },
      onIssueUpdated: (issue) => {
        if (issue.projectId === activeProjectId) {
          setPagedIssues((prev) => ({
            ...prev,
            items: prev.items.map((i) => (i.id === issue.id ? issue : i)),
          }));
        }
      },
      onIssueMoved: (evt) => {
        if (evt.projectId === activeProjectId) {
          setPagedIssues((prev) => ({
            ...prev,
            items: prev.items.map((i) =>
              i.id === evt.issueId ? { ...i, status: evt.newStatus, position: evt.position } : i
            ),
          }));
        }
      },
      onIssueDeleted: (evt) => {
        if (evt.projectId === activeProjectId) {
          setPagedIssues((prev) => ({
            ...prev,
            items: prev.items.filter((i) => i.id !== evt.issueId),
            totalCount: Math.max(0, prev.totalCount - 1),
          }));
        }
      },
      onSprintUpdated: () => {
        loadProjectBoard();
      },
    });

    return () => {
      unsubscribe();
      leaveProjectBoard(activeProjectId).catch(() => {});
    };
  }, [activeProjectId, joinProjectBoard, leaveProjectBoard, subscribeBoardEvents]);

  const handleMoveIssue = async (issue: Issue, newStatus: IssueStatus) => {
    const previous = pagedIssues;
    setPagedIssues((prev) => ({
      ...prev,
      items: prev.items.map((i) => (i.id === issue.id ? { ...i, status: newStatus } : i)),
    }));
    try {
      await api.issues.updateStatus(issue.id, newStatus);
    } catch {
      setPagedIssues(previous);
    }
  };

  if (authLoading) {
    return (
      <div className="min-h-screen bg-canvas flex items-center justify-center text-sm text-slate-400">
        Restoring authenticated session...
      </div>
    );
  }

  if (!user) {
    return <LoginPage />;
  }

  return (
    <div className="min-h-screen bg-canvas text-slate-100 flex">
      <Sidebar
        projects={projects}
        selectedProjectId={selectedProjectId}
        onSelectProject={setSelectedProjectId}
        activeTab={activeTab}
        onSelectTab={setActiveTab}
        onOpenNewProject={() => setShowCreateProject(true)}
        onOpenNewWorkspace={() => setShowCreateWorkspace(true)}
      />

      <div className="flex-1 flex flex-col min-w-0">
        <TopBar
          project={activeProject}
          cacheStatus={cacheStatus}
          onOpenNewIssue={() => setCreateIssueDefaultStatus('Todo')}
        />

        <main className="flex-1 overflow-y-auto">
          {activeTab === 'board' && activeProject && (
            <KanbanBoard
              pagedResult={pagedIssues}
              sprints={sprints}
              members={members}
              filters={filters}
              loading={loadingIssues}
              onChangeFilters={(patch) => setFilters((prev) => ({ ...prev, ...patch }))}
              onMoveIssue={handleMoveIssue}
              onSelectIssue={setSelectedIssueId}
              onQuickCreate={(status) => setCreateIssueDefaultStatus(status)}
            />
          )}

          {activeTab === 'board' && !activeProject && (
            <div className="p-12 text-center">
              <h2 className="text-base font-semibold text-white mb-2">No projects in this workspace yet</h2>
              <p className="text-xs text-slate-400 mb-4">
                Create your first project to unlock Kanban boards, Sprints, and GitHub webhook automation.
              </p>
              {(user.role === 'Admin' || user.role === 'ProjectManager') && (
                <button
                  type="button"
                  onClick={() => setShowCreateProject(true)}
                  className="px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-xs font-semibold"
                >
                  Create Project
                </button>
              )}
            </div>
          )}

          {activeTab === 'backlog' && activeProject && (
            <BacklogAndSprintsView
              project={activeProject}
              sprints={sprints}
              issues={pagedIssues.items}
              onRefresh={loadProjectBoard}
              onSelectIssue={setSelectedIssueId}
            />
          )}

          {activeTab === 'team' && (
            <TeamSettingsView members={members} onRefresh={loadWorkspaceData} />
          )}

          {activeTab === 'webhooks' && (
            <GitHubWebhookView
              project={activeProject}
              issues={pagedIssues.items}
              onRefresh={loadProjectBoard}
            />
          )}
        </main>
      </div>

      {/* Modals & Drawers */}
      {createIssueDefaultStatus && activeProject && (
        <CreateIssueModal
          projectId={activeProject.id}
          sprints={sprints}
          members={members}
          defaultStatus={createIssueDefaultStatus}
          defaultSprintId={sprints.find((s) => s.status === 'Active')?.id ?? null}
          onClose={() => setCreateIssueDefaultStatus(null)}
          onCreated={() => loadProjectBoard()}
        />
      )}

      {selectedIssueId && (
        <IssueDetailDrawer
          issueId={selectedIssueId}
          sprints={sprints}
          members={members}
          onClose={() => setSelectedIssueId(null)}
          onUpdated={() => loadProjectBoard()}
        />
      )}

      {showCreateProject && (
        <CreateProjectModal
          onClose={() => setShowCreateProject(false)}
          onCreated={async (p) => {
            await loadWorkspaceData();
            setSelectedProjectId(p.id);
            setActiveTab('board');
          }}
        />
      )}

      {showCreateWorkspace && (
        <CreateWorkspaceModal
          onClose={() => setShowCreateWorkspace(false)}
          onCreated={async (ws) => {
            await switchWorkspace(ws.id);
          }}
        />
      )}

      {/* Live SignalR Toast */}
      {toast && (
        <div className="fixed bottom-5 right-5 z-50 max-w-sm bg-elevated border border-indigo-500/40 rounded-xl p-3.5 shadow-2xl">
          <div className="text-xs font-semibold text-indigo-300">{toast.title}</div>
          <div className="text-xs text-slate-200 mt-0.5">{toast.message}</div>
        </div>
      )}
    </div>
  );
};

export function App() {
  return (
    <AuthProvider>
      <SignalRProvider>
        <WorkspaceShell />
      </SignalRProvider>
    </AuthProvider>
  );
}

export default App;
