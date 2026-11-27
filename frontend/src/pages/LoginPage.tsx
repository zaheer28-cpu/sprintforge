import React, { useState } from 'react';
import { GitBranch, KeyRound, Lock, ShieldCheck, Sparkles, Terminal } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { ApiError } from '../api/client';

const DEMO_ACCOUNTS = [
  {
    label: 'Maya Lin · Admin',
    sub: 'Acme Engineering (Full Access)',
    email: 'admin@acme.dev',
    pass: 'Admin123!',
    badge: 'Admin',
    cls: 'border-indigo-500/30 hover:border-indigo-400/60 bg-indigo-500/10',
  },
  {
    label: 'Jordan Rivera · PM',
    sub: 'Acme Engineering (Sprints & Projects)',
    email: 'pm@acme.dev',
    pass: 'Manager123!',
    badge: 'PM',
    cls: 'border-sky-500/30 hover:border-sky-400/60 bg-sky-500/10',
  },
  {
    label: 'Alex Chen · Developer',
    sub: 'Acme Engineering (Board & Issues)',
    email: 'dev@acme.dev',
    pass: 'Dev123!',
    badge: 'Developer',
    cls: 'border-emerald-500/30 hover:border-emerald-400/60 bg-emerald-500/10',
  },
  {
    label: 'Samira Patel · Admin',
    sub: 'Globex Labs (Isolated Tenant)',
    email: 'globex@globex.dev',
    pass: 'Globex123!',
    badge: 'Tenant B',
    cls: 'border-pink-500/30 hover:border-pink-400/60 bg-pink-500/10',
  },
];

export const LoginPage: React.FC = () => {
  const { login, register } = useAuth();
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('admin@acme.dev');
  const [password, setPassword] = useState('Admin123!');
  const [fullName, setFullName] = useState('');
  const [workspaceName, setWorkspaceName] = useState('');
  const [inviteToken, setInviteToken] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      if (mode === 'login') {
        await login(email, password);
      } else {
        await register({
          email,
          password,
          fullName,
          workspaceName: workspaceName || undefined,
          inviteToken: inviteToken || undefined,
        });
      }
    } catch (err) {
      if (err instanceof ApiError) {
        const firstFieldErr = err.errors ? Object.values(err.errors).flat()[0] : null;
        setError(firstFieldErr || err.detail || err.message);
      } else {
        setError('Authentication failed. Please check your credentials.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  const quickLogin = async (demoEmail: string, demoPassword: string) => {
    setEmail(demoEmail);
    setPassword(demoPassword);
    setMode('login');
    setError(null);
    setSubmitting(true);
    try {
      await login(demoEmail, demoPassword);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Login failed.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen bg-canvas flex flex-col lg:flex-row">
      {/* Left Hero Column */}
      <div className="lg:w-1/2 p-8 lg:p-14 flex flex-col justify-between border-b lg:border-b-0 lg:border-r border-border bg-gradient-to-br from-surface via-canvas to-indigo-950/20">
        <div>
          <div className="flex items-center gap-3 mb-10">
            <div className="w-10 h-10 rounded-xl bg-indigo-600 flex items-center justify-center shadow-lg shadow-indigo-600/30">
              <Terminal className="w-5 h-5 text-white" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight text-white">SprintForge</h1>
              <p className="text-xs text-slate-400">Multi-Tenant Project & Sprint Platform</p>
            </div>
          </div>

          <h2 className="text-3xl lg:text-4xl font-bold tracking-tight text-white leading-tight mb-4">
            Built for high-velocity engineering teams.
          </h2>
          <p className="text-slate-400 text-base max-w-lg mb-8 leading-relaxed">
            Strict multi-tenant workspace isolation, JWT refresh token rotation, role-based access control,
            Redis-cached Kanban filtering, real-time SignalR sync, and GitHub webhook automation.
          </p>

          <div className="grid sm:grid-cols-2 gap-3 max-w-xl">
            {[
              { icon: ShieldCheck, title: 'Multi-Tenant RBAC', desc: 'EF Core global filters + Admin/PM/Developer roles' },
              { icon: KeyRound, title: 'JWT Rotation', desc: 'HTTP-only refresh cookie + reuse detection' },
              { icon: Sparkles, title: 'SignalR + Redis', desc: 'Instant live Kanban updates & versioned cache' },
              { icon: GitBranch, title: 'GitHub Webhooks', desc: 'HMAC-SHA256 verified auto-close on Fixes #KEY' },
            ].map((item) => (
              <div key={item.title} className="p-3.5 rounded-xl bg-surface/80 border border-border">
                <item.icon className="w-4 h-4 text-indigo-400 mb-2" />
                <div className="text-sm font-semibold text-slate-100">{item.title}</div>
                <div className="text-xs text-slate-400 mt-0.5">{item.desc}</div>
              </div>
            ))}
          </div>
        </div>

        <div className="mt-10 pt-6 border-t border-border/60 text-xs text-slate-500 flex flex-wrap gap-4">
          <span>ASP.NET Core 8</span>
          <span>PostgreSQL + EF Core</span>
          <span>Redis Cache</span>
          <span>SignalR WebSockets</span>
          <span>React + TypeScript</span>
        </div>
      </div>

      {/* Right Auth Column */}
      <div className="lg:w-1/2 p-8 lg:p-14 flex items-center justify-center">
        <div className="w-full max-w-md space-y-6">
          <div className="bg-surface border border-border rounded-2xl p-6 shadow-2xl">
            <div className="flex gap-1 p-1 bg-canvas rounded-lg border border-border mb-6">
              <button
                type="button"
                onClick={() => { setMode('login'); setError(null); }}
                className={`flex-1 py-2 text-sm font-medium rounded-md transition ${
                  mode === 'login' ? 'bg-indigo-600 text-white shadow' : 'text-slate-400 hover:text-slate-200'
                }`}
              >
                Sign In
              </button>
              <button
                type="button"
                onClick={() => { setMode('register'); setError(null); }}
                className={`flex-1 py-2 text-sm font-medium rounded-md transition ${
                  mode === 'register' ? 'bg-indigo-600 text-white shadow' : 'text-slate-400 hover:text-slate-200'
                }`}
              >
                Create Workspace
              </button>
            </div>

            {error && (
              <div className="mb-4 p-3 rounded-lg bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs">
                {error}
              </div>
            )}

            <form onSubmit={handleSubmit} className="space-y-4">
              {mode === 'register' && (
                <div>
                  <label className="block text-xs font-medium text-slate-300 mb-1.5">Full Name</label>
                  <input
                    type="text"
                    required
                    value={fullName}
                    onChange={(e) => setFullName(e.target.value)}
                    placeholder="Ada Lovelace"
                    className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-sm text-slate-100 focus:outline-none focus:border-indigo-500"
                  />
                </div>
              )}

              <div>
                <label className="block text-xs font-medium text-slate-300 mb-1.5">Work Email</label>
                <input
                  type="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="name@company.com"
                  className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-sm text-slate-100 focus:outline-none focus:border-indigo-500"
                />
              </div>

              <div>
                <label className="block text-xs font-medium text-slate-300 mb-1.5">Password</label>
                <input
                  type="password"
                  required
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="••••••••"
                  className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-sm text-slate-100 focus:outline-none focus:border-indigo-500"
                />
              </div>

              {mode === 'register' && (
                <>
                  <div>
                    <label className="block text-xs font-medium text-slate-300 mb-1.5">
                      Organization / Workspace Name
                    </label>
                    <input
                      type="text"
                      value={workspaceName}
                      onChange={(e) => setWorkspaceName(e.target.value)}
                      placeholder="Acme Labs (leave blank if joining via invite)"
                      className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-sm text-slate-100 focus:outline-none focus:border-indigo-500"
                    />
                  </div>
                  <div>
                    <label className="block text-xs font-medium text-slate-300 mb-1.5">
                      Invite Token (Optional)
                    </label>
                    <input
                      type="text"
                      value={inviteToken}
                      onChange={(e) => setInviteToken(e.target.value)}
                      placeholder="Paste workspace invitation token"
                      className="w-full px-3 py-2 rounded-lg bg-canvas border border-border text-sm font-mono text-slate-100 focus:outline-none focus:border-indigo-500"
                    />
                  </div>
                </>
              )}

              <button
                type="submit"
                disabled={submitting}
                className="w-full py-2.5 px-4 rounded-lg bg-indigo-600 hover:bg-indigo-500 disabled:opacity-50 text-white font-medium text-sm transition flex items-center justify-center gap-2 shadow-lg shadow-indigo-600/20"
              >
                <Lock className="w-4 h-4" />
                {submitting ? 'Authenticating...' : mode === 'login' ? 'Sign In to Workspace' : 'Create Account & Workspace'}
              </button>
            </form>
          </div>

          {/* 1-Click Demo Personas */}
          <div className="bg-surface border border-border rounded-2xl p-5">
            <div className="flex items-center justify-between mb-3">
              <span className="text-xs font-semibold uppercase tracking-wider text-slate-400">
                1-Click Demo Workspaces & Roles
              </span>
              <span className="text-[11px] text-slate-500">Seeded Data</span>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
              {DEMO_ACCOUNTS.map((acct) => (
                <button
                  key={acct.email}
                  type="button"
                  disabled={submitting}
                  onClick={() => quickLogin(acct.email, acct.pass)}
                  className={`text-left p-2.5 rounded-xl border transition ${acct.cls}`}
                >
                  <div className="flex items-center justify-between gap-1">
                    <span className="text-xs font-semibold text-slate-100 truncate">{acct.label}</span>
                    <span className="text-[10px] px-1.5 py-0.5 rounded bg-canvas/70 text-slate-300">{acct.badge}</span>
                  </div>
                  <div className="text-[11px] text-slate-400 truncate mt-0.5">{acct.sub}</div>
                </button>
              ))}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};
