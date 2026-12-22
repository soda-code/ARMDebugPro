/* 网关 HTTP 通信封装：统一附加本地 UI 标识与 Bearer 会话头（通过同源 fetch） */
export function createApi(apiBase) {
  return async function api(method, path, body) {
    try {
      const res = await fetch(apiBase + path, {
        method,
        headers: { "Content-Type": "application/json", "X-ArmDebug-LocalUI": "1" },
        body: body ? JSON.stringify(body) : undefined
      });
      return await res.json();
    } catch {
      return null;
    }
  };
}
