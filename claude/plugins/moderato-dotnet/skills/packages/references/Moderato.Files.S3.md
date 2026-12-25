# Moderato.Files.S3

Keeps the files of [Moderato.Files](Moderato.Files.md) in Amazon S3, or a storage that speaks its API (`AWSSDK.S3`).

## Install
1. `<PackageReference Include="Moderato.Files.S3" />` in the host.
2. `builder.AddModeratoFiles(files => files.UseS3())`.
3. Credentials: the AWS default chain (IAM role, environment, profile), or `options.Credentials` in code.

## Configure
|Setting (`Moderato:Files:S3:…`)|Default|Meaning|
|-|-|-|
|`Region`|—|AWS region (`eu-west-1`); with `ServiceUrl` the region to sign for|
|`ServiceUrl`|—|A storage outside AWS (`http://localhost:9000`). One of `Region` and `ServiceUrl` is required|
|`IsPathStyle`|`false`|Bucket in the path instead of the host name; most storages outside AWS need `true`|
|`Accounts:<name>:…`|—|The same settings for a named account|

A wrong or missing setting stops the start.

## Rules
- A storage outside AWS must support `If-None-Match: *` on `PutObject` and `CompleteMultipartUpload`: without it content in the upload zone can be replaced.
- Bucket names are unique in all of AWS: set `StorageName` (`shop-prd-documents`).
- Rights: `s3:GetObject`, `s3:PutObject`, `s3:DeleteObject`, `s3:AbortMultipartUpload` on the objects, `s3:ListBucket` on the bucket (without it a missing file is an access error, not "not found"); `s3:CreateBucket` only for `ContainerCreation` `Create`.
- `FileTransfer.DirectToStorage`: a CORS rule on the `uploads` bucket for the app's origin, method `PUT`, headers `content-type,if-none-match`. The link creates, never overwrites.
- Add a lifecycle rule that aborts incomplete multipart uploads.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md)
