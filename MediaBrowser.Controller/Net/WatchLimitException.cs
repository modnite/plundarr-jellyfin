namespace MediaBrowser.Controller.Net
{
    /// <summary>
    /// As many people are watching with an account as may at once. The message is meant for the person.
    /// </summary>
    public class WatchLimitException : SecurityException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WatchLimitException"/> class.
        /// </summary>
        /// <param name="message">What to tell the person.</param>
        public WatchLimitException(string message)
            : base(message)
        {
        }
    }
}
