using Microsoft.AspNetCore.Mvc;
using RustFS.Aspire.Demo.Web.Services;

namespace RustFS.Aspire.Demo.Web.Controllers;

/// <summary>
/// 存储桶管理控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class BucketController : ControllerBase
{
    private readonly IRustFSService _s3Service;
    private readonly ILogger<BucketController> _logger;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="s3Service">RustFS 服务实例</param>
    /// <param name="logger">日志记录器</param>
    public BucketController(IRustFSService s3Service, ILogger<BucketController> logger)
    {
        _s3Service = s3Service;
        _logger = logger;
    }

    /// <summary>
    /// 获取所有存储桶列表
    /// </summary>
    /// <returns>存储桶名称列表</returns>
    [HttpGet]
    public async Task<IEnumerable<string>> List()
    {
        return await _s3Service.ListBucketsAsync();
    }

    /// <summary>
    /// 创建新存储桶
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <returns>操作结果</returns>
    [HttpPost("{bucketName}")]
    public async Task<IActionResult> Create(string bucketName)
    {
        if (string.IsNullOrWhiteSpace(bucketName))
            return BadRequest("Bucket name cannot be empty");

        await _s3Service.CreateBucketAsync(bucketName);
        return Ok();
    }

    /// <summary>
    /// 删除存储桶
    /// </summary>
    /// <param name="bucketName">存储桶名称</param>
    /// <returns>操作结果</returns>
    [HttpDelete("{bucketName}")]
    public async Task<IActionResult> Delete(string bucketName)
    {
        if (string.IsNullOrWhiteSpace(bucketName))
            return BadRequest("Bucket name cannot be empty");

        await _s3Service.DeleteBucketAsync(bucketName);
        return Ok();
    }
}
