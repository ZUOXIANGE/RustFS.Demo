using Amazon.S3;
using Amazon.S3.Model;
using RustFS.Demo.Web.Models;
using System.Net.Mime;
using Microsoft.Extensions.Options;

namespace RustFS.Demo.Web.Services;

/// <summary>
/// RustFS 服务实现类，基于 AWS SDK for .NET
/// </summary>
public class RustFSService : IRustFSService
{
    private readonly IAmazonS3 _s3Client;
    private readonly ILogger<RustFSService> _logger;
    private readonly string _serviceUrl;

    /// <summary>
    /// 构造函数，使用注入的 S3 客户端
    /// </summary>
    /// <param name="logger">日志记录器</param>
    /// <param name="s3Client">S3 客户端</param>
    /// <param name="options">S3 配置选项</param>
    public RustFSService(ILogger<RustFSService> logger, IAmazonS3 s3Client, IOptions<S3StorageOptions> options)
    {
        _logger = logger;
        _s3Client = s3Client;
        _serviceUrl = options.Value.Endpoint?.AbsoluteUri ?? "http://localhost:9000";
    }

    #region 存储桶操作
    /// <summary>
    /// 创建存储桶
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <returns>创建成功返回 true</returns>
    public async Task<bool> CreateBucketAsync(string bucketName)
    {
        try
        {
            bool hasBucket = await BucketExistsAsync(bucketName);
            if (hasBucket)
                return true;

            PutBucketRequest request = new()
            {
                BucketName = bucketName,
                UseClientRegion = false
            };

            await _s3Client.PutBucketAsync(request);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error creating bucket {bucketName}");
            throw;
        }
    }

    /// <summary>
    /// 检查存储桶是否存在
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <returns>存在返回 true，否则返回 false</returns>
    public async Task<bool> BucketExistsAsync(string bucketName)
    {
        try
        {
            ListObjectsV2Request request = new()
            {
                BucketName = bucketName,
                MaxKeys = 1
            };

            var resp = await _s3Client.ListObjectsV2Async(request);
            // 只要没抛出异常，通常意味着桶存在（或者有权限访问）
            // 如果桶不存在，AWS SDK 通常会抛出 AmazonS3Exception
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error checking bucket {bucketName}");
            // 根据具体情况，这里可能需要更细致的处理
            // 但为了简单演示，如果有异常且不是 NotFound，我们假设可能存在问题但暂时返回 false 或抛出
            // 考虑到 RustFS 的行为，这里先保守返回 false
            return false;
        }
    }

    /// <summary>
    /// 删除存储桶（会先清空其中的文件）
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <returns>删除成功返回 true</returns>
    public async Task<bool> DeleteBucketAsync(string bucketName)
    {
        //TODO 这里不能直接删除桶?
        // 首先删除存储桶中的所有对象
        var files = await ListFilesAsync(bucketName);
        if (files.Any())
        {
            DeleteObjectsRequest deleteObjectsRequest = new()
            {
                BucketName = bucketName,
                Objects = files.Select(k => new KeyVersion { Key = k }).ToList()
            };

            await _s3Client.DeleteObjectsAsync(deleteObjectsRequest);
        }

        // 删除存储桶
        DeleteBucketRequest deleteBucketRequest = new()
        {
            BucketName = bucketName
        };

        await _s3Client.DeleteBucketAsync(deleteBucketRequest);
        return true;
    }

    /// <summary>
    /// 列出所有存储桶
    /// </summary>
    /// <returns>存储桶名称列表</returns>
    public async Task<IEnumerable<string>> ListBucketsAsync()
    {
        var response = await _s3Client.ListBucketsAsync();
        return response.Buckets.Select(b => b.BucketName);
    }
    #endregion

    #region 文件操作
    /// <summary>
    /// 上传文件
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <param name="key">文件键值（文件名）</param>
    /// <param name="fileStream">文件流</param>
    /// <param name="contentType">内容类型</param>
    /// <returns>上传结果</returns>
    public async Task<UploadResult> UploadFileAsync(string bucketName, string key, Stream fileStream, string contentType)
    {
        try
        {
            // 检查存储桶是否存在，如果不存在则创建
            if (!await BucketExistsAsync(bucketName))
            {
                await CreateBucketAsync(bucketName);
            }

            PutObjectRequest request = new()
            {
                BucketName = bucketName,
                Key = key,
                InputStream = fileStream,
                ContentType = contentType ?? MediaTypeNames.Application.Octet
            };

            await _s3Client.PutObjectAsync(request);

            // 构建文件访问 URL (仅用于显示，可能需要预签名 URL 或公开访问配置)
            // 这里简单拼接
            var url = $"{_serviceUrl}/{bucketName}/{key}";
            return new UploadResult(true, url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file");
            return new UploadResult(false, ErrorMessage: ex.Message);
        }
    }

    /// <summary>
    /// 获取文件流
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <param name="key">文件键值（文件名）</param>
    /// <returns>文件流</returns>
    public async Task<Stream> GetFileAsync(string bucketName, string key)
    {
        GetObjectRequest request = new()
        {
            BucketName = bucketName,
            Key = key
        };

        var response = await _s3Client.GetObjectAsync(request);
        return response.ResponseStream;
    }

    /// <summary>
    /// 删除文件
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <param name="key">文件键值（文件名）</param>
    /// <returns>删除成功返回 true</returns>
    public async Task<bool> DeleteFileAsync(string bucketName, string key)
    {
        DeleteObjectRequest request = new()
        {
            BucketName = bucketName,
            Key = key
        };

        var response = await _s3Client.DeleteObjectAsync(request);
        // S3 删除对象即使对象不存在也会返回成功（204 No Content）
        return response.HttpStatusCode == System.Net.HttpStatusCode.NoContent || response.HttpStatusCode == System.Net.HttpStatusCode.OK;
    }

    /// <summary>
    /// 列出存储桶中的文件
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <returns>文件名列表</returns>
    public async Task<IEnumerable<string>> ListFilesAsync(string bucketName)
    {
        try
        {
            ListObjectsV2Request request = new()
            {
                BucketName = bucketName
            };

            var response = await _s3Client.ListObjectsV2Async(request);
            return response.S3Objects?.Select(o => o.Key) ?? Enumerable.Empty<string>();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return Enumerable.Empty<string>();
        }
    }
    #endregion
}

