import React, { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { getAccessToken } from '../api/client';
import { useAuth } from './AuthContext';
import type { BoardNotification, Issue, IssueComment, IssueMovedEvent, Sprint } from '../types';

export type ConnectionState = 'Disconnected' | 'Connecting' | 'Connected' | 'Reconnecting';

interface BoardEventHandlers {
  onIssueCreated?: (issue: Issue) => void;
  onIssueUpdated?: (issue: Issue) => void;
  onIssueMoved?: (evt: IssueMovedEvent) => void;
  onIssueDeleted?: (evt: { issueId: string; issueKey: string; projectId: string }) => void;
  onCommentAdded?: (comment: IssueComment) => void;
  onSprintUpdated?: (sprint: Sprint) => void;
}

interface SignalRContextValue {
  connectionState: ConnectionState;
  notifications: (BoardNotification & { id: string; read: boolean })[];
  unreadCount: number;
  markAllRead: () => void;
  joinProjectBoard: (projectId: string) => Promise<void>;
  leaveProjectBoard: (projectId: string) => Promise<void>;
  subscribeBoardEvents: (handlers: BoardEventHandlers) => () => void;
}

const SignalRContext = createContext<SignalRContextValue | null>(null);

export const SignalRProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { user } = useAuth();
  const [connectionState, setConnectionState] = useState<ConnectionState>('Disconnected');
  const [notifications, setNotifications] = useState<(BoardNotification & { id: string; read: boolean })[]>([]);
  const connectionRef = useRef<signalR.HubConnection | null>(null);
  const handlersRef = useRef<Set<BoardEventHandlers>>(new Set());
  const activeProjectRef = useRef<string | null>(null);

  useEffect(() => {
    if (!user) {
      if (connectionRef.current) {
        connectionRef.current.stop();
        connectionRef.current = null;
      }
      setConnectionState('Disconnected');
      setNotifications([]);
      return;
    }

    let cancelled = false;
    setConnectionState('Connecting');

    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/board', {
        accessTokenFactory: () => getAccessToken() || '',
      })
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connection.onreconnecting(() => !cancelled && setConnectionState('Reconnecting'));
    connection.onreconnected(async () => {
      if (cancelled) return;
      setConnectionState('Connected');
      if (activeProjectRef.current) {
        try {
          await connection.invoke('JoinProjectBoard', activeProjectRef.current);
        } catch {
          // Ignore join failure on reconnect if project changed
        }
      }
    });
    connection.onclose(() => !cancelled && setConnectionState('Disconnected'));

    connection.on('IssueCreated', (issue: Issue) => {
      handlersRef.current.forEach((h) => h.onIssueCreated?.(issue));
    });
    connection.on('IssueUpdated', (issue: Issue) => {
      handlersRef.current.forEach((h) => h.onIssueUpdated?.(issue));
    });
    connection.on('IssueMoved', (evt: IssueMovedEvent) => {
      handlersRef.current.forEach((h) => h.onIssueMoved?.(evt));
    });
    connection.on('IssueDeleted', (evt: { issueId: string; issueKey: string; projectId: string }) => {
      handlersRef.current.forEach((h) => h.onIssueDeleted?.(evt));
    });
    connection.on('CommentAdded', (comment: IssueComment) => {
      handlersRef.current.forEach((h) => h.onCommentAdded?.(comment));
    });
    connection.on('SprintUpdated', (sprint: Sprint) => {
      handlersRef.current.forEach((h) => h.onSprintUpdated?.(sprint));
    });
    connection.on('NotificationReceived', (note: BoardNotification) => {
      setNotifications((prev) => [
        { ...note, id: `${Date.now()}-${Math.random()}`, read: false },
        ...prev.slice(0, 29),
      ]);
    });

    connectionRef.current = connection;

    connection
      .start()
      .then(async () => {
        if (cancelled) return;
        setConnectionState('Connected');
        if (activeProjectRef.current) {
          try {
            await connection.invoke('JoinProjectBoard', activeProjectRef.current);
          } catch {
            // ignore
          }
        }
      })
      .catch(() => {
        if (!cancelled) setConnectionState('Disconnected');
      });

    return () => {
      cancelled = true;
      connection.stop();
    };
  }, [user?.id, user?.activeWorkspaceId]);

  const joinProjectBoard = useCallback(async (projectId: string) => {
    activeProjectRef.current = projectId;
    const conn = connectionRef.current;
    if (conn && conn.state === signalR.HubConnectionState.Connected) {
      await conn.invoke('JoinProjectBoard', projectId);
    }
  }, []);

  const leaveProjectBoard = useCallback(async (projectId: string) => {
    if (activeProjectRef.current === projectId) {
      activeProjectRef.current = null;
    }
    const conn = connectionRef.current;
    if (conn && conn.state === signalR.HubConnectionState.Connected) {
      try {
        await conn.invoke('LeaveProjectBoard', projectId);
      } catch {
        // ignore
      }
    }
  }, []);

  const subscribeBoardEvents = useCallback((handlers: BoardEventHandlers) => {
    handlersRef.current.add(handlers);
    return () => {
      handlersRef.current.delete(handlers);
    };
  }, []);

  const markAllRead = useCallback(() => {
    setNotifications((prev) => prev.map((n) => ({ ...n, read: true })));
  }, []);

  const unreadCount = notifications.filter((n) => !n.read).length;

  return (
    <SignalRContext.Provider
      value={{
        connectionState,
        notifications,
        unreadCount,
        markAllRead,
        joinProjectBoard,
        leaveProjectBoard,
        subscribeBoardEvents,
      }}
    >
      {children}
    </SignalRContext.Provider>
  );
};

export function useSignalR(): SignalRContextValue {
  const ctx = useContext(SignalRContext);
  if (!ctx) {
    throw new Error('useSignalR must be used inside SignalRProvider');
  }
  return ctx;
}
