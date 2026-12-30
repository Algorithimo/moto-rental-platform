export interface AppConfig {
  apiUrl: string;
}

export async function loadConfig(fetchFn: typeof fetch, timeoutMs: number): Promise<AppConfig> {
  const response = await fetchFn('/config.json', {});
  const { apiUrl } = (await response.json()) as AppConfig;
  if (!/^https?:\/\/./.test(apiUrl)) {
    throw new Error('config.json has no usable apiUrl');
  }
  return { apiUrl: apiUrl.replace(/\/+$/, '') };
}
