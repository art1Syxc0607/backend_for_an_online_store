using Application.Validators.Common;

namespace ApplicationTests.Validation;

public class AllowedFileTypesTests
{
    [Theory]
    [InlineData("photo.jpg", "image/jpeg", "FFD8FFE0", true)]
    [InlineData("photo.PNG", "image/png", "89504E470D0A1A0A", true)]
    [InlineData("photo.html", "image/jpeg", "FFD8FFE0", false)]
    [InlineData("photo.png", "image/jpeg", "FFD8FFE0", false)]
    [InlineData("photo.png", "image/png", "3C68746D6C3E", false)]
    [InlineData("photo.svg", "image/svg+xml", "3C7376673E", false)]
    [InlineData("movie.mp4", "video/mp4", "000000186674797069736F6D", true)]
    [InlineData("truncated.webp", "image/webp", "52494646", false)]
    public void UploadRequiresMatchingNameMimeAndHeader(string name, string mime, string hex, bool valid)
    {
        Assert.Equal(valid, AllowedFileTypes.Matches(name, mime, Convert.FromHexString(hex)));
    }
}
