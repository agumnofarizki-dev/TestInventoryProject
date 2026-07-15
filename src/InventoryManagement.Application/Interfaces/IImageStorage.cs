namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Abstracts binary image storage (upload, retrieval, deletion) so that command
/// handlers remain independent of the concrete storage provider
/// (local disk, Azure Blob Storage, AWS S3, etc.).
///
/// <para>
/// Handlers upload images during product-image create/update commands and delete
/// them during product-image remove commands. The returned URL is persisted on
/// the <c>ProductImage</c> entity and served to clients as-is.
/// </para>
/// </summary>
public interface IImageStorage
{
    /// <summary>
    /// Uploads an image from a stream and returns its publicly accessible URL.
    /// </summary>
    /// <param name="stream">The image content.</param>
    /// <param name="fileName">The original file name including extension (e.g., <c>photo.jpg</c>).</param>
    /// <param name="contentType">The MIME type of the image (e.g., <c>image/jpeg</c>).</param>
    /// <param name="cancellationToken">Propagates notification that the operation should be cancelled.</param>
    /// <returns>The absolute URL at which the uploaded image can be accessed.</returns>
    Task<string> UploadAsync(
        Stream stream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the image identified by <paramref name="imageUrl"/>.
    /// Implementations should treat a missing image as a no-op (idempotent delete).
    /// </summary>
    /// <param name="imageUrl">The absolute URL returned by a prior call to <see cref="UploadAsync"/>.</param>
    /// <param name="cancellationToken">Propagates notification that the operation should be cancelled.</param>
    Task DeleteAsync(string imageUrl, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns <c>true</c> when an image with the given URL exists in the storage backend.
    /// </summary>
    Task<bool> ExistsAsync(string imageUrl, CancellationToken cancellationToken = default);
}
