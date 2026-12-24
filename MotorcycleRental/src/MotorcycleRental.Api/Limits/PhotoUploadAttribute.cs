namespace MotorcycleRental.Api.Limits
{
    /// <summary>Marks the endpoint that receives a photo: its body may be as large as a photo, not as a JSON body.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class PhotoUploadAttribute : Attribute;
}
