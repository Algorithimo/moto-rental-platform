export interface AppConfig {
  apiUrl: string;
}

export async function loadConfig(fetchFn: typeof fetch, timeoutMs: number): Promise<AppConfig> {
  const response = await fetchFn('/config.json', {});
  const { apiUrl } = (await response.json()) as AppConfig;
  return { apiUrl: apiUrl.replace(/\/+$/, '') };
}
