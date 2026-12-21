package app.ys.sift.data.dao

import androidx.room.Room
import androidx.test.core.app.ApplicationProvider
import app.ys.sift.data.AppDatabase

fun inMemoryDb(): AppDatabase = Room.inMemoryDatabaseBuilder(
    ApplicationProvider.getApplicationContext(),
    AppDatabase::class.java,
).allowMainThreadQueries().build()
