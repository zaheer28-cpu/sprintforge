import React, { useEffect, useState } from 'react';
import { Check, Copy, MailPlus, Shield, UserPlus } from 'lucide-react';
import { api } from '../../api/client';
import { useAuth } from '../../context/AuthContext';
import type { WorkspaceInvitation, WorkspaceMember, WorkspaceRole } from '../../types';
import { Avatar, RoleBadge } from '../ui/Badges';

interface TeamSettingsViewProps {
  members: WorkspaceMember[];
  onRefresh: () => Promise<void>;
}

export const TeamSettingsView: React.FC<TeamSettingsViewProps> = ({ members, onRefresh }) => {
  const { user, refreshProfile } = useAuth();
  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteRole, setInviteRole] = useState<WorkspaceRole>('Developer');
  const [pendingInvites, setPendingInvites] = useState<WorkspaceInvitation[]>([]);
  const [myInvites, setMyInvites] = useState<WorkspaceInvitation[]>([]);
  const [copiedToken, setCopiedToken] = useState<string | null>(null);
  const [statusMsg, setStatusMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const isAdmin = user?.role === 'Admin';
  const canViewOrgInvites = user?.role === 'Admin' || user?.role === 'ProjectManager';

  const loadInvitations = async () => {
    if (!user) return;
    try {
      const mine = await api.workspaces.myInvitations();
      setMyInvites(mine);
      if (canViewOrgInvites) {
        const orgInv = await api.workspaces.invitations(user.activeWorkspaceId);
        setPendingInvites(orgInv);
      }
    } catch {
      // ignore if permission restricted
    }
  };

  useEffect(() => {
    loadInvitations();
  }, [user?.activeWorkspaceId, user?.role]);

  if (!user) return null;

  const handleInvite = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setStatusMsg(null);
    try {
      const created = await api.workspaces.invite(user.activeWorkspaceId, inviteEmail, inviteRole);
      setInviteEmail('');
      setStatusMsg(`Invitation created for ${created.email} (${created.role}). Share token: ${created.token}`);
      await loadInvitations();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Invite failed');
    }
  };

  const handleRoleChange = async (memberId: string, newRole: WorkspaceRole) => {
    setError(null);
    try {
      await api.workspaces.updateMemberRole(user.activeWorkspaceId, memberId, newRole);
      await onRefresh();
      await refreshProfile();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update role');
    }
  };

  const handleAccept = async (token: string) => {
    await api.workspaces.acceptInvitation(token);
    await refreshProfile();
    await loadInvitations();
    await onRefresh();
  };

  return (
    <div className="p-6 max-w-4xl mx-auto space-y-6">
      {error && (
        <div className="p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs">
          {error}
        </div>
      )}
      {statusMsg && (
        <div className="p-3 rounded-xl bg-emerald-500/10 border border-emerald-500/30 text-emerald-300 text-xs">
          {statusMsg}
        </div>
      )}

      {/* Invitations Addressed to Me */}
      {myInvites.length > 0 && (
        <div className="bg-indigo-950/30 border border-indigo-500/30 rounded-2xl p-5">
          <h3 className="text-sm font-semibold text-indigo-200 mb-3 flex items-center gap-2">
            <MailPlus className="w-4 h-4" />
            Pending Invitations for {user.email}
          </h3>
          <div className="space-y-2">
            {myInvites.map((inv) => (
              <div
                key={inv.id}
                className="flex items-center justify-between p-3 rounded-xl bg-surface border border-border"
              >
                <div className="text-xs">
                  <span className="text-slate-200 font-medium">Workspace ID: {inv.workspaceId.slice(0, 8)}...</span>{' '}
                  <RoleBadge role={inv.role} />
                </div>
                <button
                  type="button"
                  onClick={() => handleAccept(inv.token)}
                  className="px-3 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-xs font-semibold"
                >
                  Accept & Join
                </button>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Invite Member Card */}
      <div className="bg-surface border border-border rounded-2xl p-5">
        <div className="flex items-center justify-between mb-4">
          <div>
            <h2 className="text-sm font-semibold text-white flex items-center gap-2">
              <UserPlus className="w-4 h-4 text-indigo-400" />
              Invite Team Member
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Enforced via <code className="font-mono text-indigo-300">[Authorize(Roles = &quot;Admin&quot;)]</code>
            </p>
          </div>
          <RoleBadge role={user.role} />
        </div>

        {isAdmin ? (
          <form onSubmit={handleInvite} className="grid sm:grid-cols-4 gap-3">
            <input
              type="email"
              required
              value={inviteEmail}
              onChange={(e) => setInviteEmail(e.target.value)}
              placeholder="teammate@company.com"
              className="sm:col-span-2 px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white"
            />
            <select
              value={inviteRole}
              onChange={(e) => setInviteRole(e.target.value as WorkspaceRole)}
              className="px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white"
            >
              <option value="Developer">Developer</option>
              <option value="ProjectManager">ProjectManager</option>
              <option value="Admin">Admin</option>
            </select>
            <button
              type="submit"
              className="px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-xs font-semibold"
            >
              Send Invite
            </button>
          </form>
        ) : (
          <div className="p-3 rounded-xl bg-amber-500/10 border border-amber-500/20 text-amber-200 text-xs flex items-center gap-2">
            <Shield className="w-4 h-4 shrink-0" />
            Your current role is <strong>{user.role}</strong>. Only workspace Admins can invite members or modify RBAC roles.
          </div>
        )}
      </div>

      {/* Members Directory */}
      <div className="bg-surface border border-border rounded-2xl overflow-hidden">
        <div className="px-5 py-3.5 border-b border-border flex items-center justify-between">
          <h3 className="text-sm font-semibold text-white">Workspace Members ({members.length})</h3>
        </div>
        <div className="divide-y divide-border/60">
          {members.map((m) => (
            <div key={m.userId} className="px-5 py-3 flex items-center justify-between gap-4">
              <div className="flex items-center gap-3 min-w-0">
                <Avatar name={m.fullName} color={m.avatarColor} size="md" />
                <div className="min-w-0">
                  <div className="text-xs font-semibold text-white truncate">{m.fullName}</div>
                  <div className="text-[11px] text-slate-400 truncate">{m.email}</div>
                </div>
              </div>
              <div className="flex items-center gap-3">
                {isAdmin ? (
                  <select
                    value={m.role}
                    onChange={(e) => handleRoleChange(m.userId, e.target.value as WorkspaceRole)}
                    className="px-2.5 py-1.5 rounded-lg bg-canvas border border-border text-xs text-slate-200"
                  >
                    <option value="Admin">Admin</option>
                    <option value="ProjectManager">ProjectManager</option>
                    <option value="Developer">Developer</option>
                  </select>
                ) : (
                  <RoleBadge role={m.role} />
                )}
              </div>
            </div>
          ))}
        </div>
      </div>

      {/* Pending Org Invitations */}
      {canViewOrgInvites && pendingInvites.length > 0 && (
        <div className="bg-surface border border-border rounded-2xl overflow-hidden">
          <div className="px-5 py-3.5 border-b border-border">
            <h3 className="text-sm font-semibold text-white">Pending Workspace Invitations</h3>
          </div>
          <div className="divide-y divide-border/60">
            {pendingInvites.map((inv) => (
              <div key={inv.id} className="px-5 py-3 flex items-center justify-between gap-3 text-xs">
                <div>
                  <span className="text-slate-100 font-medium">{inv.email}</span>{' '}
                  <RoleBadge role={inv.role} />
                </div>
                <button
                  type="button"
                  onClick={() => {
                    navigator.clipboard.writeText(inv.token);
                    setCopiedToken(inv.id);
                    setTimeout(() => setCopiedToken(null), 1500);
                  }}
                  className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-canvas border border-border text-slate-300 hover:text-white font-mono text-[11px]"
                >
                  {copiedToken === inv.id ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
                  {inv.token.slice(0, 12)}...
                </button>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
};
