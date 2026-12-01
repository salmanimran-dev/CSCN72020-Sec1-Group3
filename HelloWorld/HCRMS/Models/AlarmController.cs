namespace HCRMS.Models
{
    // P15 - The room's alarm (sounder and light). The AlarmManager turns it on while
    // the room has an unacknowledged critical alert, and off once it is acknowledged.
    public class AlarmController : Controller
    {
        public AlarmController(string id) : base(id)
        {
        }
    }
}
