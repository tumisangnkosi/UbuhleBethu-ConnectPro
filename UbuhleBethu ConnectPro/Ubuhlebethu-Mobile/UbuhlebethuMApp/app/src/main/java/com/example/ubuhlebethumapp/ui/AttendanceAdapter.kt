package com.example.ubuhlebethumapp.ui

import android.graphics.Color
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.TextView
import androidx.recyclerview.widget.RecyclerView
import com.example.ubuhlebethumapp.R
import com.example.ubuhlebethumapp.model.AttendanceRecord

class AttendanceAdapter(private val list: List<AttendanceRecord>) :
    RecyclerView.Adapter<AttendanceAdapter.ViewHolder>() {

    class ViewHolder(view: View) : RecyclerView.ViewHolder(view) {
        val name: TextView = view.findViewById(R.id.tvWorkerName)
        val date: TextView = view.findViewById(R.id.tvAttendanceDate)
        val statusBtn: Button = view.findViewById(R.id.btnStatus)
    }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): ViewHolder {
        val view = LayoutInflater.from(parent.context).inflate(R.layout.item_attendance, parent, false)
        return ViewHolder(view)
    }

    override fun onBindViewHolder(holder: ViewHolder, position: Int) {
        val item = list[position]
        holder.name.text = item.workerName
        holder.date.text = item.date

        if (item.isPresent) {
            holder.statusBtn.text = "Present"
            holder.statusBtn.setBackgroundColor(Color.parseColor("#4CAF50"))
        } else {
            holder.statusBtn.text = "Absent"
            holder.statusBtn.setBackgroundColor(Color.parseColor("#F44336"))
        }

        // Toggle attendance status when button is clicked
        holder.statusBtn.setOnClickListener {
            item.isPresent = !item.isPresent
            notifyItemChanged(position)
        }
    }

    override fun getItemCount(): Int = list.size
}