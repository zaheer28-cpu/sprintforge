export type WorkspaceRole = 'Admin' | 'ProjectManager' | 'Developer';
export type IssueStatus = 'Backlog' | 'Todo' | 'InProgress' | 'InReview' | 'Done';
export type IssuePriority = 'Low' | 'Medium' | 'High' | 'Urgent';
export type IssueType = 'Task' | 'Bug' | 'Story' | 'Epic';
export type SprintStatus = 'Planned' | 'Active' | 'Completed';

export interface UserWorkspace {
  workspaceId: string;
  name: string;
  slug: string;
  role: WorkspaceRole;
}

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  avatarColor: string;
  activeWorkspaceId: string;
  role: WorkspaceRole;
  workspaces: UserWorkspace[];
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
  user: UserProfile;
}

export interface Workspace {
  id: string;
  name: string;
  slug: string;
  description?: string | null;
  myRole: WorkspaceRole;
  memberCount: number;
  projectCount: number;
  createdAt: string;
}

export interface WorkspaceMember {
  userId: string;
  email: string;
  fullName: string;
  avatarColor: string;
  role: WorkspaceRole;
  joinedAt: string;
}

export interface WorkspaceInvitation {
  id: string;
  workspaceId: string;
  email: string;
  role: WorkspaceRole;
  token: string;
  status: string;
  expiresAt: string;
  createdAt: string;
}

export interface Project {
  id: string;
  workspaceId: string;
  name: string;
  key: string;
  description?: string | null;
  githubRepository?: string | null;
  gitHubRepository?: string | null;
  nextIssueNumber: number;
  openIssuesCount: number;
  doneIssuesCount: number;
  createdAt: string;
}

export interface Sprint {
  id: string;
  projectId: string;
  name: string;
  goal?: string | null;
  status: SprintStatus;
  startDate?: string | null;
  endDate?: string | null;
  totalIssues: number;
  completedIssues: number;
  totalStoryPoints: number;
  completedStoryPoints: number;
}

export interface UserSummary {
  id: string;
  email: string;
  fullName: string;
  avatarColor: string;
}

export interface Issue {
  id: string;
  workspaceId: string;
  projectId: string;
  projectKey: string;
  sprintId?: string | null;
  sprintName?: string | null;
  issueNumber: number;
  issueKey: string;
  title: string;
  description?: string | null;
  status: IssueStatus;
  priority: IssuePriority;
  type: IssueType;
  storyPoints?: number | null;
  labels: string[];
  position: number;
  reporter: UserSummary;
  assignee?: UserSummary | null;
  dueDate?: string | null;
  gitHubPrUrl?: string | null;
  commentCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface IssueComment {
  id: string;
  issueId: string;
  body: string;
  author: UserSummary;
  createdAt: string;
}

export interface IssueActivity {
  id: string;
  actorName: string;
  action: string;
  details: string;
  createdAt: string;
}

export interface IssueDetail extends Omit<Issue, 'commentCount'> {
  comments: IssueComment[];
  activities: IssueActivity[];
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface IssueMovedEvent {
  issueId: string;
  issueKey: string;
  projectId: string;
  oldStatus: IssueStatus;
  newStatus: IssueStatus;
  position: number;
  sprintId?: string | null;
  movedBy: string;
  timestamp: string;
}

export interface BoardNotification {
  type: string;
  title: string;
  message: string;
  projectId?: string | null;
  issueId?: string | null;
  issueKey?: string | null;
  timestamp: string;
}

export interface GitHubWebhookResult {
  eventType: string;
  issuesUpdated: number;
  updatedIssueKeys: string[];
  message: string;
}
