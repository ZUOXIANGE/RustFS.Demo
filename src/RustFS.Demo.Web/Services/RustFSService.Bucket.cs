using Amazon.S3;
using Amazon.S3.Model;

namespace RustFS.Demo.Web.Services;

public partial class RustFSService
{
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

}
