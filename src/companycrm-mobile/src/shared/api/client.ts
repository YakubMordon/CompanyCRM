import NetInfo from '@react-native-community/netinfo';
import * as SecureStore from 'expo-secure-store';

const TOKEN_KEY = 'companycrm_jwt_token';
const REFRESH_TOKEN_KEY = 'companycrm_refresh_token';
const DEFAULT_API_URL = process.env.EXPO_PUBLIC_API_URL || 'http://localhost:5000';

export class OfflineAuthError extends Error {
  constructor(message = 'Cannot refresh session while offline. Using cached workspace.') {
    super(message);
    this.name = 'OfflineAuthError';
  }
}

export async function getAuthToken(): Promise<string | null> {
  return SecureStore.getItemAsync(TOKEN_KEY);
}

export async function getRefreshToken(): Promise<string | null> {
  return SecureStore.getItemAsync(REFRESH_TOKEN_KEY);
}

export async function setAuthToken(token: string): Promise<void> {
  await SecureStore.setItemAsync(TOKEN_KEY, token);
}

export async function setAuthTokens(token: string, refreshToken?: string | null): Promise<void> {
  await SecureStore.setItemAsync(TOKEN_KEY, token);
  if (refreshToken) {
    await SecureStore.setItemAsync(REFRESH_TOKEN_KEY, refreshToken);
  }
}

export async function clearAuthToken(): Promise<void> {
  await SecureStore.deleteItemAsync(TOKEN_KEY);
  await SecureStore.deleteItemAsync(REFRESH_TOKEN_KEY);
}

let refreshInFlight: Promise<string> | null = null;

async function refreshAccessToken(): Promise<string> {
  if (refreshInFlight) {
    return refreshInFlight;
  }

  refreshInFlight = (async () => {
    const net = await NetInfo.fetch();
    if (!net.isConnected) {
      throw new OfflineAuthError();
    }

    const refreshToken = await getRefreshToken();
    if (!refreshToken) {
      await clearAuthToken();
      throw new Error('Session expired. Please sign in again.');
    }

    let response: Response;
    try {
      response = await fetch(`${DEFAULT_API_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });
    } catch {
      throw new OfflineAuthError('Network error during token refresh. Staying in offline mode.');
    }

    if (response.status === 401 || response.status === 403) {
      await clearAuthToken();
      throw new Error('Session expired. Please sign in again.');
    }

    if (!response.ok) {
      throw new OfflineAuthError(`Token refresh failed (${response.status}).`);
    }

    const data = (await response.json()) as { token: string; refreshToken?: string | null };
    await setAuthTokens(data.token, data.refreshToken);
    return data.token;
  })();

  try {
    return await refreshInFlight;
  } finally {
    refreshInFlight = null;
  }
}

export async function apiRequest<T>(path: string, options: RequestInit = {}, _retry = true): Promise<T> {
  const token = await getAuthToken();
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    ...(options.headers as Record<string, string> | undefined),
  };
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const response = await fetch(`${DEFAULT_API_URL}${path}`, {
    ...options,
    headers,
  });

  if (response.status === 401 && _retry && !path.startsWith('/api/auth/')) {
    const newToken = await refreshAccessToken();
    return apiRequest<T>(
      path,
      {
        ...options,
        headers: {
          ...(options.headers as Record<string, string> | undefined),
          Authorization: `Bearer ${newToken}`,
        },
      },
      false
    );
  }

  if (!response.ok) {
    const errorText = await response.text();
    throw new Error(errorText || `Request failed with status ${response.status}`);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}
