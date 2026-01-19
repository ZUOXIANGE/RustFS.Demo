using RustFS.Demo.Web.Services;
using Scalar.AspNetCore;
using Amazon.S3;
using Amazon.Runtime;
using Microsoft.Extensions.Options;
using RustFS.Demo.Web.Models;
using Amazon;

var builder = WebApplication.CreateBuilder(args);

// 添加服务默认配置 (Aspire)
builder.AddServiceDefaults();

// 配置 S3StorageOptions
builder.Services.Configure<S3StorageOptions>(options =>
{
    var config = builder.Configuration;
    var serviceUrl = config["services:rustfs:s3-api:0"] ?? config["RustFS:ServiceUrl"] ?? "http://localhost:9000";
    options.Endpoint = new Uri(serviceUrl);
    options.AccessKey = config["RustFS:AccessKey"] ?? "rustfsadmin";
    options.SecretKey = config["RustFS:SecretKey"] ?? "rustfsadmin";
    options.Region = "us-east-1";
});

// 注册 AmazonS3Client
builder.Services.AddSingleton<IAmazonS3>(provider =>
{
    var options = provider.GetRequiredService<IOptions<S3StorageOptions>>().Value;

    var config = options.Endpoint != null
        ? new AmazonS3Config
        {
            ServiceURL = options.Endpoint.AbsoluteUri,
            ForcePathStyle = true, // RustFS/MinIO 需要
            UseHttp = true
        }
        : new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region) };

    if (options.UseInstanceProfile)
    {
        // 使用默认凭证链（包括 Instance Profile、环境变量等），替代已过时的 FallbackCredentialsFactory
        return new AmazonS3Client(config);
    }

    if (!string.IsNullOrEmpty(options.AccessKey))
    {
        return new AmazonS3Client(
            new BasicAWSCredentials(
                options.AccessKey,
                options.SecretKey),
            config);
    }

    return new AmazonS3Client(config);
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// 注册 RustFSService
builder.Services.AddSingleton<IRustFSService, RustFSService>();

var app = builder.Build();

// 配置 HTTP 请求管道
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// 启用静态文件 (wwwroot)
app.UseDefaultFiles(); // 允许 index.html 作为默认页
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

// 显示控制器
app.MapControllers();

// 简单的 fallback，如果访问根路径但没有找到静态文件（UseDefaultFiles通常会处理），或API未匹配
// app.MapFallbackToFile("index.html"); 

app.Run();

