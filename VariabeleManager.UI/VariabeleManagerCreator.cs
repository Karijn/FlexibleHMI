using FlexibleHMI.Interfaces;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VariabeleManager.UI
{
    /// <summary>Provides the document-tree option for creating a Variable Manager.</summary>
    public class VariabeleManagerCreator : TreeItemOption
    {
        /// <summary>Creates the Variable Manager tree option.</summary>
        /// <param name="serviceProvider">The service provider used to create document items.</param>
        public VariabeleManagerCreator(IServiceProvider serviceProvider)
            : base(jsonkey, defaultname, defaultgroup, defaultdescription, GetIcon(), serviceProvider)
        {
        }

        internal const string jsonkey = "propertymanager";
        internal const string defaultname = "Variable Manager";
        internal const string defaultgroup = "Properties";
        internal const string defaultdescription = "a variable manager";

        internal static ImageSource defaultimage() => GetIcon(); //  CreateDiamondImage(Colors.BlueViolet);

        internal static ImageSource GetIcon()
        {
            var uri = new Uri("pack://application:,,,/VariabeleManager.UI;component/Resources/Properties.png", UriKind.Absolute);

            return new BitmapImage(uri);
        }
    }
}