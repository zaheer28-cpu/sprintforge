import React, { useState } from 'react';
import { CheckCircle2, GitBranch, Play, ShieldAlert, Webhook } from 'lucide-react';
import { api } from '../../api/client';
import type { GitHubWebhookResult, Issue, Project } from '../../types';

interface GitHubWebhookViewProps {
  project: Project | null;
  issues: Issue[];
  onRefresh: () => Promise<void>;
}

export const GitHubWebhookView: React.FC<GitHubWebhookViewProps> = ({ project, issues, onRefresh }) => {
  const defaultTarget =
    issues.find((i) => i.issueKey === 'ISSUE-123')?.issueKey ||
    issues.find((i) => i.status !== 'Done')?.issueKey ||
    'ISSUE-123';

  const [eventType, setEventType] = useState<'push' | 'pull_request'>('push');
  const [issueKey, setIssueKey] = useState(defaultTarget);
  const [secret, setSecret] = useState('sprintforge-github-webhook-secret');
  const [actor, setActor] = useState('alex-chen');
  const [result, setResult] = useState<GitHubWebhookResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);

  const buildPayload = () => {
    const repo = project?.gitHubRepository || 'acme/core-platform';
    if (eventType === 'push') {
      return {
        repository: { full_name: repo },
        pusher: { name: actor },
        commits: [
          {
            id: 'a7f91c2d88e01',
            message: `feat: finalize integration\n\nFixes #${issueKey}`,
            author: { name: actor },
          },
        ],
      };
    }
    return {
      action: 'closed',
      repository: { full_name: repo },
      pull_request: {
        number: 42,
        merged: true,
        title: `Fixes #${issueKey}`,
        body: `Automatically verified via CI pipeline. Resolves #${issueKey}`,
        html_url: `https://github.com/${repo}/pull/42`,
        user: { login: actor },
      },
    };
  };

  const handleSimulate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setResult(null);
    setSending(true);
    try {
      const res = await api.webhooks.sendSignedGitHubWebhook(eventType, buildPayload(), secret);
      setResult(res);
      await onRefresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Webhook rejected');
    } finally {
      setSending(false);
    }
  };

  return (
    <div className="p-6 max-w-4xl mx-auto space-y-6">
      <div className="bg-surface border border-border rounded-2xl p-6">
        <div className="flex items-start gap-3 mb-4">
          <div className="w-10 h-10 rounded-xl bg-emerald-500/15 border border-emerald-500/30 flex items-center justify-center shrink-0">
            <Webhook className="w-5 h-5 text-emerald-400" />
          </div>
          <div>
            <h2 className="text-base font-bold text-white">GitHub Webhook Automation</h2>
            <p className="text-xs text-slate-400 mt-1">
              Endpoint <code className="font-mono text-indigo-300">POST /api/webhooks/github</code> verifies{' '}
              <code className="font-mono text-slate-300">X-Hub-Signature-256</code> via constant-time HMAC-SHA256,
              detects <code className="font-mono text-emerald-300">Fixes #ISSUE-123</code> in commits or merged PRs,
              transitions the ticket to <strong>Done</strong>, invalidates Redis cache, and broadcasts live over SignalR.
            </p>
          </div>
        </div>

        <form onSubmit={handleSimulate} className="space-y-4 mt-5 pt-5 border-t border-border">
          <div className="grid sm:grid-cols-4 gap-3">
            <div>
              <label className="block text-[11px] font-medium text-slate-400 mb-1">GitHub Event</label>
              <select
                value={eventType}
                onChange={(e) => setEventType(e.target.value as 'push' | 'pull_request')}
                className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white"
              >
                <option value="push">push (Commit)</option>
                <option value="pull_request">pull_request (Merged PR)</option>
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-medium text-slate-400 mb-1">Target Issue Key</label>
              <input
                type="text"
                required
                value={issueKey}
                onChange={(e) => setIssueKey(e.target.value.toUpperCase())}
                placeholder="ISSUE-123"
                className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-xs font-mono text-white"
              />
            </div>

            <div>
              <label className="block text-[11px] font-medium text-slate-400 mb-1">GitHub Author</label>
              <input
                type="text"
                required
                value={actor}
                onChange={(e) => setActor(e.target.value)}
                className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-xs text-white"
              />
            </div>

            <div>
              <label className="block text-[11px] font-medium text-slate-400 mb-1">HMAC Webhook Secret</label>
              <input
                type="text"
                required
                value={secret}
                onChange={(e) => setSecret(e.target.value)}
                className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-xs font-mono text-white"
              />
            </div>
          </div>

          <pre className="p-3.5 rounded-xl bg-canvas border border-border text-[11px] font-mono text-slate-300 overflow-x-auto">
            {JSON.stringify(buildPayload(), null, 2)}
          </pre>

          <div className="flex items-center justify-between gap-3">
            <span className="text-[11px] text-slate-400 flex items-center gap-1.5">
              <GitBranch className="w-3.5 h-3.5 text-indigo-400" />
              Signed in-browser with WebCrypto HMAC-SHA256 & sent directly to /api/webhooks/github
            </span>
            <button
              type="submit"
              disabled={sending}
              className="px-4 py-2 rounded-lg bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-semibold flex items-center gap-1.5 disabled:opacity-50"
            >
              <Play className="w-3.5 h-3.5" />
              {sending ? 'Sending Signed Webhook...' : 'Send Signed GitHub Webhook'}
            </button>
          </div>
        </form>

        {error && (
          <div className="mt-4 p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs flex items-center gap-2">
            <ShieldAlert className="w-4 h-4 shrink-0" />
            {error}
          </div>
        )}

        {result && (
          <div className="mt-4 p-4 rounded-xl bg-emerald-500/10 border border-emerald-500/30 text-emerald-200 text-xs flex items-start gap-2.5">
            <CheckCircle2 className="w-4 h-4 text-emerald-400 shrink-0 mt-0.5" />
            <div>
              <div className="font-semibold">{result.message}</div>
              <div className="text-emerald-300/80 mt-0.5">
                Event: {result.eventType} · Issues transitioned to Done:{' '}
                <span className="font-mono">{result.updatedIssueKeys.join(', ') || 'None'}</span>
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
};
