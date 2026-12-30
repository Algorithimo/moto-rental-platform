export interface AppConfig {
  apiUrl: string;
}

export async function loadConfig(fetchFn: typeof fetch, timeoutMs: number): Promise<AppConfig> {
  const response = await fetchFn('/config.json', {});
  return (await response.json()) as AppConfig;
}
