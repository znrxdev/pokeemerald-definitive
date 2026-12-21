namespace Emerald.Application;

public sealed partial class CampaignMenuSession
{
    private void AddTrainerContacts(List<MatchContact> contacts)
    {
        Add("CALVIN", "Route 102", "I've been training the Pokémon I caught near Oldale.");
        Add("HALEY", "Route 104", "I keep training my Pokémon here. I hope you'll stop by again.");
        Add("WINSTON", "Route 104", "You can find me on the road by the woods.");
        Add("CINDY", "Route 104", "I take my Pokémon to the route to practice.");
        Add("JAMES", "Petalburg Woods", "I'm still watching for Bug Pokémon in the woods.");
        void Add(string name, string location, string message)
        {
            if (Flag("FLAG_POKENAV_CONTACT_" + name))
                contacts.Add(new(name, location, message));
        }
    }
}
