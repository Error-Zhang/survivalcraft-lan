using System.Xml.Linq;
using TemplatesDatabase;
using XmlUtilities;

namespace GameEntitySystem {
    public class EntityData {
        public int Id;

        public ValuesDictionary ValuesDictionary;

        public EntityData() { }

        public EntityData(GameDatabase gameDatabase, XElement entityNode) {
            Id = XmlUtils.GetAttributeValue<int>(entityNode, "Id");
            string templateName = XmlUtils.GetAttributeValue<string>(entityNode, "Name");
            DatabaseObject databaseObject = gameDatabase.Database.FindDatabaseObject(templateName, gameDatabase.EntityTemplateType, true);
            ValuesDictionary = gameDatabase.CreateEntityTemplateValues(databaseObject);
            ValuesDictionary.ApplyOverrides(entityNode);
        }

        public EntityData(GameDatabase gameDatabase, ValuesDictionary valuesDictionary) {
            Id = valuesDictionary.GetValue<int>("Id");
            string templateName = valuesDictionary.GetValue<string>("Name");
            DatabaseObject databaseObject = gameDatabase.Database.FindDatabaseObject(templateName, gameDatabase.EntityTemplateType, true);
            ValuesDictionary = gameDatabase.CreateEntityTemplateValues(databaseObject);
            ValuesDictionary.ApplyOverrides(valuesDictionary.GetValue<ValuesDictionary>("Overrides"));
        }

        public void Save(XElement entityNode) {
            XmlUtils.SetAttributeValue(entityNode, "Id", Id);
            XmlUtils.SetAttributeValue(entityNode, "Name", ValuesDictionary.DatabaseObject.Name);
            ValuesDictionary.Save(entityNode);
        }

        public void Save(ValuesDictionary valuesDictionary) {
            valuesDictionary.SetValue("Id", Id);
            valuesDictionary.SetValue("Name", ValuesDictionary.DatabaseObject.Name);
            valuesDictionary.SetValue("Overrides", ValuesDictionary);
        }
    }
}
