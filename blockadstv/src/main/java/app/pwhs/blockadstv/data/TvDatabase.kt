package app.pwhs.blockadstv.data

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase
import app.pwhs.shared.data.dao.CustomDnsRuleDao
import app.pwhs.shared.data.dao.DnsLogDao
import app.pwhs.shared.data.dao.FilterListDao
import app.pwhs.shared.data.dao.FirewallRuleDao
import app.pwhs.shared.data.dao.PortRuleDao
import app.pwhs.shared.data.dao.WhitelistDomainDao
import app.pwhs.shared.data.entities.CustomDnsRule
import app.pwhs.shared.data.entities.DnsLogEntry
import app.pwhs.shared.data.entities.FilterList
import app.pwhs.shared.data.entities.FirewallRule
import app.pwhs.shared.data.entities.PortRule
import app.pwhs.shared.data.entities.WhitelistDomain

@Database(
    entities = [
        DnsLogEntry::class,
        FilterList::class,
        WhitelistDomain::class,
        CustomDnsRule::class,
        FirewallRule::class,
        PortRule::class,
    ],
    version = 5,
    exportSchema = false,
)
abstract class TvDatabase : RoomDatabase() {

    abstract fun dnsLogDao(): DnsLogDao
    abstract fun filterListDao(): FilterListDao
    abstract fun whitelistDomainDao(): WhitelistDomainDao
    abstract fun customDnsRuleDao(): CustomDnsRuleDao
    abstract fun firewallRuleDao(): FirewallRuleDao
    abstract fun portRuleDao(): PortRuleDao

    companion object {
        @Volatile
        private var INSTANCE: TvDatabase? = null

        fun getInstance(context: Context): TvDatabase {
            return INSTANCE ?: synchronized(this) {
                INSTANCE ?: buildDatabase(context).also { INSTANCE = it }
            }
        }

        private val MIGRATION_1_2 = object : Migration(1, 2) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL("CREATE TABLE IF NOT EXISTS `whitelist_domains` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `domain` TEXT NOT NULL, `addedTimestamp` INTEGER NOT NULL)")
                db.execSQL("CREATE TABLE IF NOT EXISTS `custom_dns_rules` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `rule` TEXT NOT NULL, `ruleType` TEXT NOT NULL, `domain` TEXT NOT NULL, `isEnabled` INTEGER NOT NULL, `addedTimestamp` INTEGER NOT NULL)")
            }
        }

        private val MIGRATION_2_3 = object : Migration(2, 3) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL("CREATE TABLE IF NOT EXISTS `firewall_rules` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `packageName` TEXT NOT NULL, `isEnabled` INTEGER NOT NULL)")
                db.execSQL("CREATE UNIQUE INDEX IF NOT EXISTS `index_firewall_rules_packageName` ON `firewall_rules` (`packageName`)")
            }
        }

        private val MIGRATION_3_4 = object : Migration(3, 4) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL("CREATE TABLE IF NOT EXISTS `port_rules` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `packageName` TEXT NOT NULL, `direction` TEXT NOT NULL, `protocol` TEXT NOT NULL, `portStart` INTEGER NOT NULL, `portEnd` INTEGER NOT NULL, `action` TEXT NOT NULL, `isEnabled` INTEGER NOT NULL, `presetId` TEXT NOT NULL, `note` TEXT NOT NULL, `createdAt` INTEGER NOT NULL)")
                db.execSQL("CREATE INDEX IF NOT EXISTS `index_port_rules_packageName` ON `port_rules` (`packageName`)")
                db.execSQL("CREATE INDEX IF NOT EXISTS `index_port_rules_presetId` ON `port_rules` (`presetId`)")
            }
        }

        private val MIGRATION_4_5 = object : Migration(4, 5) {
            override fun migrate(db: SupportSQLiteDatabase) {
                addColumnIfMissing(db, "dns_logs", "countryCode", "TEXT NOT NULL DEFAULT ''")
                db.execSQL("CREATE INDEX IF NOT EXISTS `index_dns_logs_appName` ON `dns_logs` (`appName`)")
                db.execSQL("CREATE INDEX IF NOT EXISTS `index_dns_logs_countryCode` ON `dns_logs` (`countryCode`)")
                addColumnIfMissing(db, "filter_lists", "scriptletsUrl", "TEXT NOT NULL DEFAULT ''")
                addColumnIfMissing(db, "whitelist_domains", "isEnabled", "INTEGER NOT NULL DEFAULT 1")
                addColumnIfMissing(db, "custom_dns_rules", "packageName", "TEXT NOT NULL DEFAULT ''")
                addColumnIfMissing(db, "firewall_rules", "blockWifi", "INTEGER NOT NULL DEFAULT 1")
                addColumnIfMissing(db, "firewall_rules", "blockMobileData", "INTEGER NOT NULL DEFAULT 1")
                addColumnIfMissing(db, "firewall_rules", "scheduleEnabled", "INTEGER NOT NULL DEFAULT 0")
                addColumnIfMissing(db, "firewall_rules", "scheduleStartHour", "INTEGER NOT NULL DEFAULT 22")
                addColumnIfMissing(db, "firewall_rules", "scheduleStartMinute", "INTEGER NOT NULL DEFAULT 0")
                addColumnIfMissing(db, "firewall_rules", "scheduleEndHour", "INTEGER NOT NULL DEFAULT 6")
                addColumnIfMissing(db, "firewall_rules", "scheduleEndMinute", "INTEGER NOT NULL DEFAULT 0")
            }
        }

        private val ALL_MIGRATIONS = arrayOf(MIGRATION_1_2, MIGRATION_2_3, MIGRATION_3_4, MIGRATION_4_5)

        private fun addColumnIfMissing(db: SupportSQLiteDatabase, table: String, column: String, definition: String) {
            var exists = false
            db.query("PRAGMA table_info(`$table`)").use { cursor ->
                val nameIndex = cursor.getColumnIndex("name")
                while (cursor.moveToNext()) {
                    if (cursor.getString(nameIndex) == column) {
                        exists = true
                        break
                    }
                }
            }
            if (!exists) db.execSQL("ALTER TABLE `$table` ADD COLUMN `$column` $definition")
        }

        private fun buildDatabase(context: Context): TvDatabase {
            return Room.databaseBuilder(
                context.applicationContext,
                TvDatabase::class.java,
                "blockadstv_database",
            )
                .addMigrations(*ALL_MIGRATIONS)
                .fallbackToDestructiveMigration(false)
                .build()
        }
    }
}
