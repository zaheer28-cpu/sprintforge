import type {
  AuthResponse,
  GitHubWebhookResult,
  Issue,
  IssueComment,
  IssueDetail,
  PagedResult,
  Project,
  Sprint,
  UserProfile,
  Workspace,
  WorkspaceInvitation,
  WorkspaceMember,
  WorkspaceRole,
} from '../types';

let inMemoryAccessToken: string | null = null;
let activeRefreshPromise: Promise<AuthResponse | null> | null = null;

const SESSION_HINT_KEY = 'sf_has_session';

export function hasSessionHint(): boolean {
  try {
    return localStorage.getItem(SESSION_HINT_KEY) === '1';
  } catch {
    return false;
  }
}

function setSessionHint(active: boolean): void {
  try {
    if (active) localStorage.setItem(SESSION_HINT_KEY, '1');
    else localStorage.removeItem(SESSION_HINT_KEY);
  } catch {
    // ignore storage errors
  }
}

export function getAccessToken(): string | null {
  return inMemoryAccessToken;
}

export function setAccessToken(token: string | null): void {
  inMemoryAccessToken = token;
}

export class ApiError extends Error {
  status: number;
  detail: string;
  errors?: Record<string, string[]>;

  constructor(status: number, title: string, detail: string, errors?: Record<string, string[]>) {
    super(detail || title);
    this.status = status;
    this.detail = detail;
    this.errors = errors;
  }
}

async function parseError(res: Response): Promise<ApiError> {
  try {
    const data = await res.json();
    return new ApiError(
      res.status,
      data.title || res.statusText,
      data.detail || data.message || res.statusText,
      data.errors
    );
  } catch {
    return new ApiError(res.status, res.statusText, res.statusText);
  }
}

export async function refreshSession(): Promise<AuthResponse | null> {
  if (activeRefreshPromise) {
    return activeRefreshPromise;
  }

  activeRefreshPromise = (async () => {
    try {
      const res = await fetch('/api/auth/refresh', {
        method: 'POST',
        credentials: 'include',
      });
      if (!res.ok) {
        setAccessToken(null);
        setSessionHint(false);
        return null;
      }
      const data: AuthResponse = await res.json();
      setAccessToken(data.accessToken);
      setSessionHint(true);
      return data;
    } catch {
      setAccessToken(null);
      return null;
    } finally {
      activeRefreshPromise = null;
    }
  })();

  return activeRefreshPromise;
}

async function request<T>(
  path: string,
  options: RequestInit = {},
  retryOn401 = true
): Promise<{ data: T; headers: Headers }> {
  const headers = new Headers(options.headers || {});
  if (!headers.has('Content-Type') && options.body && typeof options.body === 'string') {
    headers.set('Content-Type', 'application/json');
  }
  if (inMemoryAccessToken) {
    headers.set('Authorization', `Bearer ${inMemoryAccessToken}`);
  }

  const res = await fetch(path, {
    ...options,
    headers,
    credentials: 'include',
  });

  if (res.status === 401 && retryOn401 && !path.startsWith('/api/auth/')) {
    const refreshed = await refreshSession();
    if (refreshed) {
      return request<T>(path, options, false);
    }
  }

  if (!res.ok) {
    throw await parseError(res);
  }

  if (res.status === 204) {
    return { data: undefined as T, headers: res.headers };
  }

  const data = (await res.json()) as T;
  return { data, headers: res.headers };
}

export const api = {
  auth: {
    register: async (payload: {
      email: string;
      password: string;
      fullName: string;
      workspaceName?: string;
      inviteToken?: string;
    }) => {
      const { data } = await request<AuthResponse>('/api/auth/register', {
        method: 'POST',
        body: JSON.stringify(payload),
      }, false);
      setAccessToken(data.accessToken);
      setSessionHint(true);
      return data;
    },
    login: async (email: string, password: string) => {
      const { data } = await request<AuthResponse>('/api/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      }, false);
      setAccessToken(data.accessToken);
      setSessionHint(true);
      return data;
    },
    switchWorkspace: async (workspaceId: string) => {
      const { data } = await request<AuthResponse>(`/api/auth/switch-workspace/${workspaceId}`, {
        method: 'POST',
      });
      setAccessToken(data.accessToken);
      setSessionHint(true);
      return data;
    },
    logout: async () => {
      await fetch('/api/auth/logout', { method: 'POST', credentials: 'include' });
      setAccessToken(null);
      setSessionHint(false);
    },
    me: async () => (await request<UserProfile>('/api/auth/me')).data,
  },

  workspaces: {
    list: async () => (await request<Workspace[]>('/api/workspaces')).data,
    create: async (name: string, description?: string) =>
      (await request<Workspace>('/api/workspaces', {
        method: 'POST',
        body: JSON.stringify({ name, description }),
      })).data,
    members: async (workspaceId: string) =>
      (await request<WorkspaceMember[]>(`/api/workspaces/${workspaceId}/members`)).data,
    invitations: async (workspaceId: string) =>
      (await request<WorkspaceInvitation[]>(`/api/workspaces/${workspaceId}/invitations`)).data,
    myInvitations: async () =>
      (await request<WorkspaceInvitation[]>('/api/workspaces/invitations/my')).data,
    invite: async (workspaceId: string, email: string, role: WorkspaceRole) =>
      (await request<WorkspaceInvitation>(`/api/workspaces/${workspaceId}/invite`, {
        method: 'POST',
        body: JSON.stringify({ email, role }),
      })).data,
    acceptInvitation: async (token: string) =>
      (await request<Workspace>('/api/workspaces/invitations/accept', {
        method: 'POST',
        body: JSON.stringify({ token }),
      })).data,
    updateMemberRole: async (workspaceId: string, userId: string, role: WorkspaceRole) =>
      (await request<WorkspaceMember>(`/api/workspaces/${workspaceId}/members/${userId}/role`, {
        method: 'PATCH',
        body: JSON.stringify({ role }),
      })).data,
  },

  projects: {
    list: async () => (await request<Project[]>('/api/projects')).data,
    create: async (payload: { name: string; key: string; description?: string; gitHubRepository?: string }) =>
      (await request<Project>('/api/projects', {
        method: 'POST',
        body: JSON.stringify(payload),
      })).data,
    delete: async (projectId: string) =>
      (await request<void>(`/api/projects/${projectId}`, { method: 'DELETE' })).data,
  },

  sprints: {
    list: async (projectId: string) =>
      (await request<Sprint[]>(`/api/projects/${projectId}/sprints`)).data,
    create: async (projectId: string, payload: { name: string; goal?: string; startDate?: string; endDate?: string }) =>
      (await request<Sprint>(`/api/projects/${projectId}/sprints`, {
        method: 'POST',
        body: JSON.stringify(payload),
      })).data,
    start: async (sprintId: string) =>
      (await request<Sprint>(`/api/sprints/${sprintId}/start`, { method: 'PATCH' })).data,
    complete: async (sprintId: string, moveUnfinishedToSprintId?: string | null) =>
      (await request<Sprint>(`/api/sprints/${sprintId}/complete`, {
        method: 'PATCH',
        body: JSON.stringify({ moveUnfinishedToSprintId: moveUnfinishedToSprintId || null }),
      })).data,
  },

  issues: {
    list: async (
      projectId: string,
      params: {
        status?: string;
        assigneeId?: string;
        priority?: string;
        type?: string;
        sprintId?: string;
        backlogOnly?: boolean;
        search?: string;
        sortBy?: string;
        sortDir?: 'asc' | 'desc';
        page?: number;
        pageSize?: number;
      } = {}
    ): Promise<{ result: PagedResult<Issue>; cacheStatus: string }> => {
      const qs = new URLSearchParams();
      if (params.status) qs.set('status', params.status);
      if (params.assigneeId) qs.set('assigneeId', params.assigneeId);
      if (params.priority) qs.set('priority', params.priority);
      if (params.type) qs.set('type', params.type);
      if (params.sprintId) qs.set('sprintId', params.sprintId);
      if (params.backlogOnly) qs.set('backlogOnly', 'true');
      if (params.search) qs.set('search', params.search);
      if (params.sortBy) qs.set('sortBy', params.sortBy);
      if (params.sortDir) qs.set('sortDir', params.sortDir);
      qs.set('page', String(params.page ?? 1));
      qs.set('pageSize', String(params.pageSize ?? 50));

      const { data, headers } = await request<PagedResult<Issue>>(`/api/projects/${projectId}/issues?${qs.toString()}`);
      return {
        result: data,
        cacheStatus: headers.get('X-Cache') || 'MISS',
      };
    },
    get: async (issueId: string) => (await request<IssueDetail>(`/api/issues/${issueId}`)).data,
    create: async (
      projectId: string,
      payload: {
        title: string;
        description?: string;
        status?: string;
        priority?: string;
        type?: string;
        storyPoints?: number | null;
        labels?: string[];
        sprintId?: string | null;
        assigneeId?: string | null;
      }
    ) =>
      (await request<Issue>(`/api/projects/${projectId}/issues`, {
        method: 'POST',
        body: JSON.stringify(payload),
      })).data,
    update: async (
      issueId: string,
      payload: {
        title: string;
        description?: string | null;
        status: string;
        priority: string;
        type: string;
        storyPoints?: number | null;
        labels?: string[];
        sprintId?: string | null;
        assigneeId?: string | null;
      }
    ) =>
      (await request<Issue>(`/api/issues/${issueId}`, {
        method: 'PUT',
        body: JSON.stringify(payload),
      })).data,
    updateStatus: async (issueId: string, status: string, position?: number, sprintId?: string | null) =>
      (await request<Issue>(`/api/issues/${issueId}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status, position, sprintId }),
      })).data,
    delete: async (issueId: string) =>
      (await request<void>(`/api/issues/${issueId}`, { method: 'DELETE' })).data,
    addComment: async (issueId: string, body: string) =>
      (await request<IssueComment>(`/api/issues/${issueId}/comments`, {
        method: 'POST',
        body: JSON.stringify({ body }),
      })).data,
  },

  webhooks: {
    sendSignedGitHubWebhook: async (
      eventType: 'push' | 'pull_request',
      payloadObj: unknown,
      secret: string
    ): Promise<GitHubWebhookResult> => {
      const rawBody = JSON.stringify(payloadObj);
      const enc = new TextEncoder();
      const key = await crypto.subtle.importKey(
        'raw',
        enc.encode(secret),
        { name: 'HMAC', hash: 'SHA-256' },
        false,
        ['sign']
      );
      const sigBuffer = await crypto.subtle.sign('HMAC', key, enc.encode(rawBody));
      const sigHex = Array.from(new Uint8Array(sigBuffer))
        .map((b) => b.toString(16).padStart(2, '0'))
        .join('');

      const res = await fetch('/api/webhooks/github', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'X-GitHub-Event': eventType,
          'X-Hub-Signature-256': `sha256=${sigHex}`,
        },
        body: rawBody,
      });

      if (!res.ok) {
        throw await parseError(res);
      }
      return (await res.json()) as GitHubWebhookResult;
    },
  },
};
