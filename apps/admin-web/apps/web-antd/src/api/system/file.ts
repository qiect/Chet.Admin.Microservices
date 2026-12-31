import { requestClient } from '#/api/request';

/**
 * 获取文件列表
 * @param params 查询参数
 * @returns 文件列表
 */
export async function getFileListApi(params?: any) {
  return requestClient.get('/files', { params });
}

/**
 * 上传文件
 * @param file 待上传的文件对象
 * @returns 上传结果,包含文件访问地址等信息
 */
export async function uploadFileApi(file: File) {
  const formData = new FormData();
  formData.append('file', file);
  return requestClient.post('/files/upload', formData, {
    headers: { 'Content-Type': 'multipart/form-data' },
  });
}

/**
 * 为静态上传路径（uploads/xxx）换取带签名的临时访问 URL
 * /uploads 需要 Authorization 头或签名参数，<img> 标签无法携带请求头，需经此接口换取签名地址
 * @param path 静态路径，形如 uploads/<storedName>
 * @returns 带签名与过期时间的访问 URL
 */
export async function resolveFileUrlApi(path: string) {
  return requestClient.get<{ fileUrl: string }>('/files/file-url', {
    params: { path },
  });
}

/**
 * 根据文件ID获取文件信息
 * @param id 文件ID
 * @returns 文件信息
 */
export async function getFileApi(id: number) {
  return requestClient.get(`/files/${id}`);
}

/**
 * 下载文件（携带 Token，返回 Blob）
 * 后端返回的是原始文件流（非 ApiResponse JSON），需要用 responseReturn: 'body' 跳过 success 校验
 * @param id 文件ID
 */
export async function downloadFileApi(id: number) {
  return requestClient.get<Blob>(`/files/${id}/download`, {
    responseType: 'blob',
    responseReturn: 'body',
  });
}

/**
 * 删除文件
 * @param id 文件ID
 * @returns 删除结果
 */
export async function deleteFileApi(id: number) {
  return requestClient.delete(`/files/${id}`);
}
